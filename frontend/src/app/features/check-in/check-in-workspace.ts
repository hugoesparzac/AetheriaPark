import { HttpErrorResponse } from '@angular/common/http';
import {
  Component,
  computed,
  DestroyRef,
  ElementRef,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { CheckInRide, CheckInService, CheckInTicket } from './check-in.service';
import { QrScanner, QrScannerStartResult } from './qr-scanner';

type CameraState = 'idle' | 'starting' | QrScannerStartResult | 'stopped';

const DuplicateScanWindowMs = 3000;

@Component({
  selector: 'app-check-in-workspace',
  imports: [ReactiveFormsModule],
  templateUrl: './check-in-workspace.html',
  styleUrl: './check-in-workspace.css',
})
export class CheckInWorkspace {
  private readonly checkInService = inject(CheckInService);
  private readonly qrScanner = inject(QrScanner);
  private readonly formBuilder = inject(NonNullableFormBuilder);
  private readonly destroyRef = inject(DestroyRef);
  private readonly ticketInput = viewChild<ElementRef<HTMLInputElement>>('ticketCode');
  private readonly cameraVideo = viewChild<ElementRef<HTMLVideoElement>>('cameraVideo');
  private lastScanCode: string | null = null;
  private lastScanAt = 0;
  private cameraRequest = 0;

  protected readonly form = this.formBuilder.group({
    rideId: ['', Validators.required],
    ticketCode: ['', [Validators.required, Validators.maxLength(32)]],
  });
  protected readonly rides = signal<CheckInRide[]>([]);
  protected readonly ridesLoading = signal(true);
  protected readonly ridesError = signal<string | null>(null);
  protected readonly submitting = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly confirmation = signal<CheckInTicket | null>(null);
  protected readonly cameraState = signal<CameraState>('idle');
  protected readonly cameraMessage = computed(() => {
    switch (this.cameraState()) {
      case 'starting':
        return 'Solicitando permiso de cámara…';
      case 'scanning':
        return 'Escáner activo. Apunta al QR del boleto.';
      case 'denied':
        return 'Permiso de cámara denegado. Usa el código manual.';
      case 'unavailable':
        return 'Cámara no disponible. Usa el código manual.';
      case 'stopped':
        return 'Escáner detenido. Puedes usar el código manual.';
      case 'error':
        return 'No se pudo iniciar la cámara. Usa el código manual.';
      default:
        return 'Escáner inactivo. Puedes validar con el código manual.';
    }
  });
  protected readonly cameraActive = computed(
    () => this.cameraState() === 'scanning' || this.cameraState() === 'starting'
  );
  protected readonly liveMessage = computed(() => {
    const ticket = this.confirmation();
    return ticket ? `Ingreso validado para el ticket ${ticket.ticketCode}.` : '';
  });

  constructor() {
    this.loadRides();
    this.form.controls.rideId.valueChanges
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => {
        this.error.set(null);
        if (this.cameraActive()) {
          this.stopCamera();
        }
      });
    this.destroyRef.onDestroy(() => {
      this.cameraRequest++;
      this.qrScanner.stop();
    });
  }

  protected reloadRides(): void {
    this.loadRides();
  }

  protected submit(): void {
    if (this.submitting()) {
      return;
    }

    const rideId = this.form.controls.rideId.value;
    const ticketCode = this.form.controls.ticketCode.value.trim();
    if (!rideId || ticketCode.length === 0) {
      this.form.markAllAsTouched();
      return;
    }

    this.submitting.set(true);
    this.error.set(null);
    this.confirmation.set(null);
    this.checkInService.checkIn(rideId, ticketCode).subscribe({
      next: (ticket) => {
        this.submitting.set(false);
        this.confirmation.set(ticket);
        this.form.controls.ticketCode.reset();
        this.ticketInput()?.nativeElement.focus();
      },
      error: (error: unknown) => {
        this.submitting.set(false);
        this.confirmation.set(null);
        this.lastScanCode = null;
        this.error.set(checkInErrorMessage(error));
      },
    });
  }

  protected async toggleCamera(): Promise<void> {
    if (this.cameraActive()) {
      this.stopCamera();
      return;
    }

    const video = this.cameraVideo()?.nativeElement;
    if (!video || !this.form.controls.rideId.value) {
      this.form.controls.rideId.markAsTouched();
      this.error.set('Selecciona una atracción antes de activar el escáner.');
      return;
    }

    const request = ++this.cameraRequest;
    this.error.set(null);
    this.cameraState.set('starting');
    try {
      const result = await this.qrScanner.start(video, (value) => this.handleScan(value));
      if (request === this.cameraRequest) {
        this.cameraState.set(result);
      }
    } catch {
      if (request === this.cameraRequest) {
        this.cameraState.set('error');
      }
    }
  }

  protected formatTurn(usageDate: string, usageTime: string): string {
    const [year, month, day] = usageDate.split('-');
    const [hour, minute] = usageTime.split(':');
    return `${day}/${month}/${year} ${hour}:${minute}`;
  }

  protected formatCheckIn(checkedInAt: string, parkTimeZone: string): string {
    return new Intl.DateTimeFormat('es-MX', {
      dateStyle: 'short',
      timeStyle: 'short',
      hourCycle: 'h23',
      timeZone: parkTimeZone,
    }).format(new Date(checkedInAt));
  }

  private loadRides(): void {
    this.ridesLoading.set(true);
    this.ridesError.set(null);
    this.checkInService.rides().subscribe({
      next: (rides) => {
        this.rides.set(rides);
        this.ridesLoading.set(false);
        if (rides.length === 1) {
          this.form.controls.rideId.setValue(rides[0].id);
        } else if (!rides.some((ride) => ride.id === this.form.controls.rideId.value)) {
          this.form.controls.rideId.setValue('');
        }
      },
      error: (error: unknown) => {
        this.ridesLoading.set(false);
        this.ridesError.set(ridesErrorMessage(error));
      },
    });
  }

  private handleScan(value: string): void {
    if (!this.form.controls.rideId.value) {
      return;
    }

    const now = Date.now();
    if (this.lastScanCode === value && now - this.lastScanAt < DuplicateScanWindowMs) {
      return;
    }

    this.lastScanCode = value;
    this.lastScanAt = now;
    if (this.submitting()) {
      return;
    }

    this.form.controls.ticketCode.setValue(value);
    this.submit();
  }

  private stopCamera(): void {
    this.cameraRequest++;
    this.qrScanner.stop();
    this.cameraState.set('stopped');
  }
}

function checkInErrorMessage(error: unknown): string {
  if (error instanceof HttpErrorResponse) {
    const problem = error.error as {
      detail?: string;
      errors?: Record<string, string[]>;
    } | null;
    const firstError = problem?.errors ? Object.values(problem.errors).flat()[0] : undefined;
    return firstError ?? problem?.detail ?? 'No se pudo validar el ingreso. Intenta nuevamente.';
  }

  return 'No se pudo validar el ingreso. Intenta nuevamente.';
}

function ridesErrorMessage(error: unknown): string {
  if (error instanceof HttpErrorResponse) {
    const detail = (error.error as { detail?: string } | null)?.detail;
    return detail ?? 'No se pudieron cargar las atracciones. Intenta nuevamente.';
  }

  return 'No se pudieron cargar las atracciones. Intenta nuevamente.';
}
