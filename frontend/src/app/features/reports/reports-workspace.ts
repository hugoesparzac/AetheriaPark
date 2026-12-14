import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  DailyTicketsReport,
  ReportContext,
  ReportRideOption,
  ReportService,
} from './report.service';

@Component({
  selector: 'app-reports-workspace',
  imports: [ReactiveFormsModule],
  templateUrl: './reports-workspace.html',
  styleUrl: './reports-workspace.css',
})
export class ReportsWorkspace {
  private readonly reportService = inject(ReportService);
  private readonly formBuilder = inject(NonNullableFormBuilder);
  private readonly destroyRef = inject(DestroyRef);
  private reportRequest = 0;

  protected readonly form = this.formBuilder.group({
    date: ['', Validators.required],
    rideId: [''],
  });
  protected readonly context = signal<ReportContext | null>(null);
  protected readonly contextLoading = signal(true);
  protected readonly contextError = signal<string | null>(null);
  protected readonly report = signal<DailyTicketsReport | null>(null);
  protected readonly reportLoading = signal(false);
  protected readonly reportError = signal<string | null>(null);

  constructor() {
    this.loadContext();
  }

  protected submit(): void {
    if (this.reportLoading()) {
      return;
    }

    if (this.form.controls.date.invalid) {
      this.form.controls.date.markAsTouched();
      return;
    }

    this.loadReport();
  }

  protected reloadContext(): void {
    this.loadContext();
  }

  protected rideOptionLabel(ride: ReportRideOption): string {
    switch (ride.status) {
      case 'Inactive':
        return `${ride.name} (Desactivada)`;
      case 'Removed':
        return `${ride.name} (Eliminada)`;
      case 'Active':
      default:
        return ride.name;
    }
  }

  protected formatDate(value: string): string {
    const [year, month, day] = value.split('-');
    if (!year || !month || !day) {
      return value;
    }

    return `${day}/${month}/${year}`;
  }

  private loadContext(): void {
    this.contextLoading.set(true);
    this.contextError.set(null);
    this.reportService
      .context()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (context) => {
          this.context.set(context);
          this.contextLoading.set(false);
          this.form.controls.date.setValue(context.parkDate);
          this.loadReport();
        },
        error: (error: unknown) => {
          this.contextLoading.set(false);
          this.contextError.set(reportErrorMessage(error));
        },
      });
  }

  private loadReport(): void {
    const { date, rideId } = this.form.getRawValue();
    const requestId = ++this.reportRequest;
    this.reportLoading.set(true);
    this.reportError.set(null);
    this.reportService
      .dailyTickets(date, rideId || undefined)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (report) => {
          if (requestId !== this.reportRequest) {
            return;
          }

          this.report.set(report);
          this.reportLoading.set(false);
        },
        error: (error: unknown) => {
          if (requestId !== this.reportRequest) {
            return;
          }

          this.reportLoading.set(false);
          this.reportError.set(reportErrorMessage(error));
        },
      });
  }
}

function reportErrorMessage(error: unknown): string {
  if (error instanceof HttpErrorResponse) {
    const problem = error.error as {
      detail?: string;
      errors?: Record<string, string[]>;
    } | null;
    const firstError = problem?.errors ? Object.values(problem.errors).flat()[0] : undefined;
    return firstError ?? problem?.detail ?? 'No se pudo consultar el reporte. Intenta nuevamente.';
  }

  return 'No se pudo consultar el reporte. Intenta nuevamente.';
}
