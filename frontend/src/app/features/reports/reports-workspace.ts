import { DecimalPipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  DailyRevenueReport,
  DailyTicketsReport,
  MonthlyRevenueReport,
  OperatorAssignmentsReport,
  ReportContext,
  ReportRideOption,
  ReportRideStatus,
  ReportService,
  TopMonthlyBuyerReport,
  TopSellingRideReport,
} from './report.service';

@Component({
  selector: 'app-reports-workspace',
  imports: [DecimalPipe, ReactiveFormsModule],
  templateUrl: './reports-workspace.html',
  styleUrl: './reports-workspace.css',
})
export class ReportsWorkspace {
  private readonly reportService = inject(ReportService);
  private readonly formBuilder = inject(NonNullableFormBuilder);
  private readonly destroyRef = inject(DestroyRef);
  private reportRequest = 0;
  private dailyRevenueRequest = 0;
  private monthlyRevenueRequest = 0;
  private operatorAssignmentsRequest = 0;
  private topBuyerRequest = 0;
  private topSellingRideRequest = 0;

  protected readonly form = this.formBuilder.group({
    date: ['', Validators.required],
    rideId: [''],
  });
  protected readonly dailyRevenueForm = this.formBuilder.group({
    date: ['', Validators.required],
  });
  protected readonly monthlyRevenueForm = this.formBuilder.group({
    month: ['', Validators.required],
    year: [
      '',
      [
        Validators.required,
        Validators.min(2000),
        Validators.max(2100),
        Validators.pattern(/^\d{4}$/),
      ],
    ],
  });
  protected readonly topBuyerForm = this.formBuilder.group({
    month: ['', Validators.required],
    year: [
      '',
      [
        Validators.required,
        Validators.min(2000),
        Validators.max(2100),
        Validators.pattern(/^\d{4}$/),
      ],
    ],
  });
  protected readonly monthOptions = [
    { value: '01', label: 'Enero' },
    { value: '02', label: 'Febrero' },
    { value: '03', label: 'Marzo' },
    { value: '04', label: 'Abril' },
    { value: '05', label: 'Mayo' },
    { value: '06', label: 'Junio' },
    { value: '07', label: 'Julio' },
    { value: '08', label: 'Agosto' },
    { value: '09', label: 'Septiembre' },
    { value: '10', label: 'Octubre' },
    { value: '11', label: 'Noviembre' },
    { value: '12', label: 'Diciembre' },
  ];
  protected readonly context = signal<ReportContext | null>(null);
  protected readonly contextLoading = signal(true);
  protected readonly contextError = signal<string | null>(null);
  protected readonly report = signal<DailyTicketsReport | null>(null);
  protected readonly reportLoading = signal(false);
  protected readonly reportError = signal<string | null>(null);
  protected readonly dailyRevenue = signal<DailyRevenueReport | null>(null);
  protected readonly dailyRevenueLoading = signal(false);
  protected readonly dailyRevenueError = signal<string | null>(null);
  protected readonly monthlyRevenue = signal<MonthlyRevenueReport | null>(null);
  protected readonly monthlyRevenueLoading = signal(false);
  protected readonly monthlyRevenueError = signal<string | null>(null);
  protected readonly operatorAssignments = signal<OperatorAssignmentsReport | null>(null);
  protected readonly operatorAssignmentsLoading = signal(false);
  protected readonly operatorAssignmentsError = signal<string | null>(null);
  protected readonly topBuyer = signal<TopMonthlyBuyerReport | null>(null);
  protected readonly topBuyerLoading = signal(false);
  protected readonly topBuyerError = signal<string | null>(null);
  protected readonly topSellingRide = signal<TopSellingRideReport | null>(null);
  protected readonly topSellingRideLoading = signal(false);
  protected readonly topSellingRideError = signal<string | null>(null);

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

  protected submitDailyRevenue(): void {
    if (this.dailyRevenueLoading()) {
      return;
    }

    if (this.dailyRevenueForm.controls.date.invalid) {
      this.dailyRevenueForm.controls.date.markAsTouched();
      return;
    }

    this.loadDailyRevenue();
  }

  protected submitMonthlyRevenue(): void {
    if (this.monthlyRevenueLoading()) {
      return;
    }

    if (this.monthlyRevenueForm.invalid) {
      this.monthlyRevenueForm.markAllAsTouched();
      return;
    }

    this.loadMonthlyRevenue();
  }

  protected submitTopBuyer(): void {
    if (this.topBuyerLoading()) {
      return;
    }

    if (this.topBuyerForm.invalid) {
      this.topBuyerForm.markAllAsTouched();
      this.topBuyer.set(null);
      return;
    }

    this.loadTopBuyer();
  }

  protected reloadContext(): void {
    this.loadContext();
  }

  protected refreshOperatorAssignments(): void {
    if (this.operatorAssignmentsLoading()) {
      return;
    }

    this.loadOperatorAssignments();
  }

  protected refreshTopSellingRide(): void {
    if (this.topSellingRideLoading()) {
      return;
    }

    this.loadTopSellingRide();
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

  protected rideStatusLabel(status: ReportRideStatus): string {
    switch (status) {
      case 'Active':
        return 'Activa';
      case 'Inactive':
        return 'Desactivada';
      case 'Removed':
        return 'Eliminada';
      default:
        return status;
    }
  }

  protected monthLabel(month: number): string {
    return this.monthOptions[month - 1]?.label ?? '';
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
          this.dailyRevenueForm.controls.date.setValue(context.parkDate);
          const [parkYear, parkMonth] = context.parkDate.split('-');
          this.monthlyRevenueForm.controls.month.setValue(parkMonth ?? '');
          this.monthlyRevenueForm.controls.year.setValue(parkYear ?? '');
          this.topBuyerForm.controls.month.setValue(parkMonth ?? '');
          this.topBuyerForm.controls.year.setValue(parkYear ?? '');
          this.loadReport();
          this.loadDailyRevenue();
          this.loadMonthlyRevenue();
          this.loadOperatorAssignments();
          this.loadTopBuyer();
          this.loadTopSellingRide();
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

  private loadDailyRevenue(): void {
    const { date } = this.dailyRevenueForm.getRawValue();
    const requestId = ++this.dailyRevenueRequest;
    this.dailyRevenueLoading.set(true);
    this.dailyRevenueError.set(null);
    this.reportService
      .dailyRevenue(date)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (report) => {
          if (requestId !== this.dailyRevenueRequest) {
            return;
          }

          this.dailyRevenue.set(report);
          this.dailyRevenueLoading.set(false);
        },
        error: (error: unknown) => {
          if (requestId !== this.dailyRevenueRequest) {
            return;
          }

          this.dailyRevenueLoading.set(false);
          this.dailyRevenueError.set(reportErrorMessage(error));
        },
      });
  }

  private loadMonthlyRevenue(): void {
    const { month, year } = this.monthlyRevenueForm.getRawValue();
    const requestId = ++this.monthlyRevenueRequest;
    this.monthlyRevenueLoading.set(true);
    this.monthlyRevenueError.set(null);
    this.reportService
      .monthlyRevenue(month, String(year))
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (report) => {
          if (requestId !== this.monthlyRevenueRequest) {
            return;
          }

          this.monthlyRevenue.set(report);
          this.monthlyRevenueLoading.set(false);
        },
        error: (error: unknown) => {
          if (requestId !== this.monthlyRevenueRequest) {
            return;
          }

          this.monthlyRevenueLoading.set(false);
          this.monthlyRevenueError.set(reportErrorMessage(error));
        },
      });
  }

  private loadTopBuyer(): void {
    const { month, year } = this.topBuyerForm.getRawValue();
    const requestId = ++this.topBuyerRequest;
    this.topBuyerLoading.set(true);
    this.topBuyerError.set(null);
    this.reportService
      .topMonthlyBuyer(month, String(year))
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (report) => {
          if (requestId !== this.topBuyerRequest) {
            return;
          }

          this.topBuyer.set(report);
          this.topBuyerLoading.set(false);
        },
        error: (error: unknown) => {
          if (requestId !== this.topBuyerRequest) {
            return;
          }

          this.topBuyerLoading.set(false);
          this.topBuyerError.set(reportErrorMessage(error));
        },
      });
  }

  private loadTopSellingRide(): void {
    const requestId = ++this.topSellingRideRequest;
    this.topSellingRideLoading.set(true);
    this.topSellingRideError.set(null);
    this.reportService
      .topSellingRide()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (report) => {
          if (requestId !== this.topSellingRideRequest) {
            return;
          }

          this.topSellingRide.set(report);
          this.topSellingRideLoading.set(false);
        },
        error: (error: unknown) => {
          if (requestId !== this.topSellingRideRequest) {
            return;
          }

          this.topSellingRideLoading.set(false);
          this.topSellingRideError.set(reportErrorMessage(error));
        },
      });
  }

  private loadOperatorAssignments(): void {
    const requestId = ++this.operatorAssignmentsRequest;
    this.operatorAssignmentsLoading.set(true);
    this.operatorAssignmentsError.set(null);
    this.reportService
      .operatorAssignments()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (report) => {
          if (requestId !== this.operatorAssignmentsRequest) {
            return;
          }

          this.operatorAssignments.set(report);
          this.operatorAssignmentsLoading.set(false);
        },
        error: (error: unknown) => {
          if (requestId !== this.operatorAssignmentsRequest) {
            return;
          }

          this.operatorAssignmentsLoading.set(false);
          this.operatorAssignmentsError.set(reportErrorMessage(error));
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
