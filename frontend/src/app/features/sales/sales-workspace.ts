import { DecimalPipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import {
  afterNextRender,
  Component,
  computed,
  DestroyRef,
  effect,
  ElementRef,
  HostListener,
  inject,
  Injector,
  signal,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { PagedDirectory } from '../../shared/pagination/paged-directory';
import { Pagination } from '../../shared/pagination/pagination';
import {
  trimmedEmail,
  trimmedMaxLength,
  trimmedRequired,
} from '../../shared/forms/trimmed-validators';
import { buyerApiErrorMessage } from '../buyers/buyer-api-error';
import { Buyer, BuyerInput } from '../buyers/buyer.service';
import {
  SaleContext,
  SaleDetail,
  SaleInput,
  SaleListItem,
  SaleRide,
  SaleService,
  SaleSlot,
  SaleSummary,
  SaleTicketSummary,
} from './sale.service';
import { Voucher } from './voucher';
import { VoucherCard } from './voucher-card';
import { downloadVoucherPng } from './voucher-png';

@Component({
  selector: 'app-sales-workspace',
  imports: [DecimalPipe, Pagination, ReactiveFormsModule, VoucherCard],
  templateUrl: './sales-workspace.html',
  styleUrl: './sales-workspace.css',
})
export class SalesWorkspace extends PagedDirectory {
  private readonly saleService = inject(SaleService);
  private readonly formBuilder = inject(NonNullableFormBuilder);
  private readonly destroyRef = inject(DestroyRef);
  private readonly elementRef = inject(ElementRef);
  private readonly injector = inject(Injector);
  private readonly saleSummaryTitle = viewChild<ElementRef<HTMLElement>>('saleSummaryTitle');
  private readonly voucherPreviewTitle = viewChild<ElementRef<HTMLElement>>('voucherPreviewTitle');
  private lastVoucherTrigger: HTMLElement | null = null;
  private searchTimer: ReturnType<typeof setTimeout> | undefined;
  private historySearchTimer: ReturnType<typeof setTimeout> | undefined;
  private searchSequence = 0;
  private slotsSequence = 0;
  private rescheduleSlotsSequence = 0;
  private ticketActionSequence = 0;
  private hasLoadedHistory = false;
  private saleDateFormatter: Intl.DateTimeFormat | null = null;
  private saleDateFormatterTimeZone: string | null = null;
  private lastRescheduleTrigger: HTMLElement | null = null;
  private lastCancelTrigger: HTMLElement | null = null;

  protected readonly buyers = signal<Buyer[]>([]);
  protected readonly selectedBuyer = signal<Buyer | null>(null);
  protected readonly cart = signal<CartTicket[]>([]);
  protected readonly completedSale = signal<SaleSummary | null>(null);
  protected readonly saleSaving = signal(false);
  protected readonly saleError = signal<string | null>(null);
  protected readonly cartTotal = computed(() =>
    this.cart().reduce((total, ticket) => total + ticket.unitPrice, 0)
  );
  protected readonly sales = signal<SaleListItem[]>([]);
  protected readonly saleDetail = signal<SaleDetail | null>(null);
  protected readonly saleDetailLoading = signal(false);
  protected readonly saleDetailError = signal<string | null>(null);
  protected readonly ticketActionSuccess = signal<string | null>(null);
  protected readonly ticketActionError = signal<string | null>(null);
  protected readonly ticketActionSaleId = signal<string | null>(null);
  protected readonly rescheduleTicketId = signal<string | null>(null);
  protected readonly rescheduleSaleId = signal<string | null>(null);
  protected readonly rescheduleDateControl = this.formBuilder.control('');
  protected readonly rescheduleSlots = signal<SaleSlot[]>([]);
  protected readonly rescheduleSlotsContext = signal<RescheduleSlotsContext | null>(null);
  protected readonly rescheduleSlotsLoading = signal(false);
  protected readonly rescheduleSlotsQueried = signal(false);
  protected readonly rescheduleSlotsError = signal<string | null>(null);
  protected readonly rescheduleSaving = signal(false);
  protected readonly confirmingCancelTicketId = signal<string | null>(null);
  protected readonly confirmingCancelSaleId = signal<string | null>(null);
  protected readonly confirmingSaleId = signal<string | null>(null);
  protected readonly confirmingSaleCancel = signal(false);
  protected readonly cancelSaving = signal(false);
  protected readonly voucherPreview = signal<Voucher[] | null>(null);
  protected readonly lastOpenedSaleId = signal<string | null>(null);
  protected readonly historyLoading = signal(true);
  protected readonly historySearching = signal(false);
  protected readonly historyError = signal<string | null>(null);
  protected readonly historySearchTerm = signal('');
  protected readonly historySearchControl = this.formBuilder.control('');
  protected readonly rides = signal<SaleRide[]>([]);
  protected readonly slots = signal<SaleSlot[]>([]);
  protected readonly slotsContext = signal<SlotsContext | null>(null);
  protected readonly ridesLoading = signal(true);
  protected readonly slotsLoading = signal(false);
  protected readonly slotsQueried = signal(false);
  protected readonly ridesError = signal<string | null>(null);
  protected readonly slotsError = signal<string | null>(null);
  protected readonly parkDate = signal<string | null>(null);
  protected readonly windowEndDate = signal<string | null>(null);
  protected readonly parkTimeZone = signal<string | null>(null);
  protected readonly contextError = signal<string | null>(null);
  protected readonly searching = signal(false);
  protected readonly saving = signal(false);
  protected readonly searchTerm = signal('');
  protected readonly searchError = signal<string | null>(null);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly buyerSuccessMessage = signal<string | null>(null);
  protected readonly saleSuccessMessage = signal<string | null>(null);
  protected readonly searchControl = this.formBuilder.control('');
  protected readonly slotForm = this.formBuilder.group({
    rideId: ['', trimmedRequired],
    date: ['', trimmedRequired],
  });
  protected readonly buyerForm = this.formBuilder.group({
    firstName: ['', [trimmedRequired, trimmedMaxLength(100)]],
    lastName: ['', [trimmedRequired, trimmedMaxLength(100)]],
    documentNumber: ['', [trimmedRequired, trimmedMaxLength(30)]],
    email: ['', [trimmedEmail, trimmedMaxLength(255)]],
    phone: ['', [trimmedMaxLength(30)]],
  });

  constructor() {
    super();
    effect(() => {
      const active = this.voucherPreview() !== null;
      document.body.classList.toggle('voucher-print-active', active);
      this.setPortalChromeInert(active);
    });
    this.searchControl.valueChanges.pipe(takeUntilDestroyed()).subscribe((search) => {
      const normalizedSearch = search.trim();
      this.cancelPendingSearch();
      if (normalizedSearch === this.searchTerm()) {
        return;
      }

      this.searchTimer = setTimeout(() => {
        this.searchTimer = undefined;
        this.searchBuyers(normalizedSearch);
      }, 300);
    });
    this.historySearchControl.valueChanges.pipe(takeUntilDestroyed()).subscribe((search) => {
      const normalizedSearch = search.trim();
      this.cancelPendingHistorySearch();
      if (normalizedSearch === this.historySearchTerm()) {
        return;
      }

      this.historySearchTimer = setTimeout(() => {
        this.historySearchTimer = undefined;
        this.historySearchTerm.set(normalizedSearch);
        this.page.set(1);
        this.loadHistory();
      }, 300);
    });
    this.slotForm.valueChanges.pipe(takeUntilDestroyed()).subscribe(() => {
      this.clearSlots();
    });
    this.rescheduleDateControl.valueChanges
      .pipe(takeUntilDestroyed())
      .subscribe(() => this.resetRescheduleSlots());
    this.destroyRef.onDestroy(() => {
      this.cancelPendingSearch();
      this.cancelPendingHistorySearch();
      document.body.classList.remove('voucher-print-active');
      this.setPortalChromeInert(false);
    });
    this.loadContext();
    this.loadRides();
    this.loadHistory();
  }

  protected loadSlots(): void {
    const { rideId, date } = this.slotForm.getRawValue();
    const sequence = ++this.slotsSequence;
    this.slots.set([]);
    this.slotsContext.set(null);
    this.slotsQueried.set(false);
    this.slotsError.set(null);
    if (rideId.length === 0 || date.length === 0) {
      this.slotsError.set('Selecciona una atracción y una fecha.');
      return;
    }

    if (this.parkDate() === null || this.windowEndDate() === null) {
      this.slotsError.set('Espera a que se cargue la fecha del parque.');
      return;
    }

    if (!this.isWithinSaleWindow(date)) {
      this.slotsError.set('La fecha debe estar dentro de los próximos 7 días.');
      return;
    }

    this.slotsLoading.set(true);
    this.saleService.slots(rideId, date).subscribe({
      next: (slots) => {
        if (sequence !== this.slotsSequence) {
          return;
        }

        this.slotsLoading.set(false);
        this.slotsQueried.set(true);
        this.slots.set(slots);
        this.slotsContext.set({ rideId, date });
      },
      error: (error: unknown) => {
        if (sequence !== this.slotsSequence) {
          return;
        }

        this.slotsLoading.set(false);
        this.slotsError.set(slotsErrorMessage(error));
        if (
          error instanceof HttpErrorResponse &&
          error.status === 400 &&
          (error.error as { title?: string } | null)?.title === 'Fecha fuera de ventana'
        ) {
          this.loadContext();
        }
      },
    });
  }

  protected isWithinSaleWindow(value: string): boolean {
    const parkDate = this.parkDate();
    const windowEndDate = this.windowEndDate();
    if (parkDate === null || windowEndDate === null || value.length === 0) {
      return false;
    }

    return value >= parkDate && value <= windowEndDate;
  }

  protected formatTime(time: string): string {
    return time.slice(0, 5);
  }

  protected formatDisplayDate(value: string): string {
    const [year, month, day] = value.split('-');
    return `${day}/${month}/${year}`;
  }

  protected formatSaleDate(value: string): string {
    const fallback = `${this.formatDisplayDate(value.slice(0, 10))} ${value.slice(11, 16)}`;
    const timeZone = this.parkTimeZone();
    if (timeZone === null) {
      return fallback;
    }

    try {
      const parts = this.getSaleDateFormatter(timeZone).formatToParts(new Date(value));
      const part = (type: Intl.DateTimeFormatPartTypes): string =>
        parts.find((entry) => entry.type === type)?.value ?? '';
      return `${part('day')}/${part('month')}/${part('year')} ${part('hour')}:${part('minute')}`;
    } catch {
      return fallback;
    }
  }

  protected ticketCountLabel(count: number): string {
    return count === 1 ? '1 ticket' : `${count} tickets`;
  }

  protected historyEmptyMessage(): string {
    return this.historySearchTerm().trim().length > 0
      ? 'No se encontraron ventas con ese criterio.'
      : 'No hay ventas registradas.';
  }

  protected changeHistoryPage(page: number): void {
    this.goToPage(page, () => this.loadHistory());
  }

  protected changeHistoryPageSize(pageSize: number): void {
    this.setPageSize(pageSize, () => this.loadHistory());
  }

  protected openSale(saleId: string): void {
    if (
      this.saleDetailLoading() ||
      this.saleSaving() ||
      this.rescheduleSaving() ||
      this.cancelSaving()
    ) {
      return;
    }

    const previousDetailId = this.saleDetail()?.id;
    if (this.completedSale()?.id === saleId) {
      this.completedSale.set(null);
    }

    this.lastOpenedSaleId.set(saleId);
    this.saleDetailLoading.set(true);
    this.saleDetailError.set(null);
    this.saleDetail.set(null);
    this.clearActionStateForSaleIds(previousDetailId, saleId);
    this.saleService
      .getSale(saleId)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (detail) => {
          this.saleDetail.set(detail);
          this.saleDetailLoading.set(false);
        },
        error: (error: unknown) => {
          this.saleDetailLoading.set(false);
          this.saleDetailError.set(saleDetailErrorMessage(error));
        },
      });
  }

  protected retrySaleDetail(): void {
    const saleId = this.lastOpenedSaleId();
    if (saleId !== null) {
      this.openSale(saleId);
    }
  }

  protected closeSaleDetail(): void {
    const detailId = this.saleDetail()?.id;
    this.saleDetail.set(null);
    this.saleDetailError.set(null);
    this.lastOpenedSaleId.set(null);
    this.clearActionStateForSaleIds(detailId);
  }

  protected openTicketVoucher(ticket: SaleTicketSummary, buyer: Buyer): void {
    this.showVouchers([this.toVoucher(ticket, buyer)]);
  }

  protected openSaleVouchers(tickets: SaleTicketSummary[], buyer: Buyer): void {
    this.showVouchers(tickets.map((ticket) => this.toVoucher(ticket, buyer)));
  }

  protected downloadVoucher(voucher: Voucher): void {
    downloadVoucherPng(voucher);
  }

  protected closeVoucherPreview(): void {
    this.voucherPreview.set(null);
    const trigger = this.lastVoucherTrigger;
    this.lastVoucherTrigger = null;
    afterNextRender(() => trigger?.focus(), { injector: this.injector });
  }

  @HostListener('document:keydown.escape')
  protected closeVoucherOnEscape(): void {
    if (this.voucherPreview() !== null) {
      this.closeVoucherPreview();
    }
  }

  protected printVouchers(): void {
    window.print();
  }

  protected startReschedule(ticket: SaleTicketSummary): void {
    if (this.rescheduleSaving() || this.cancelSaving()) {
      return;
    }

    this.lastRescheduleTrigger =
      document.activeElement instanceof HTMLElement ? document.activeElement : null;
    this.rescheduleTicketId.set(ticket.id);
    this.rescheduleSaleId.set(this.findSaleIdForTicket(ticket.id));
    this.resetRescheduleSlots();
    this.rescheduleDateControl.setValue(this.parkDate() ?? ticket.usageDate);
    this.confirmingCancelTicketId.set(null);
    this.confirmingSaleId.set(null);
    this.confirmingSaleCancel.set(false);
    this.clearTicketActionMessages();
  }

  protected closeReschedule(): void {
    if (this.rescheduleSaving() || this.cancelSaving()) {
      return;
    }

    const saleId = this.rescheduleSaleId();
    this.rescheduleTicketId.set(null);
    this.rescheduleSaleId.set(null);
    this.resetRescheduleSlots();
    this.clearTicketActionMessages();
    this.restoreRescheduleFocus(saleId);
  }

  protected loadRescheduleSlots(): void {
    const ticket = this.findActionTicket(this.rescheduleTicketId());
    if (ticket === null) {
      return;
    }

    const date = this.rescheduleDateControl.getRawValue();
    this.resetRescheduleSlots();
    if (this.rescheduleSaving() || this.cancelSaving()) {
      return;
    }

    if (date.length === 0) {
      this.rescheduleSlotsError.set('Selecciona una fecha.');
      return;
    }

    if (!this.isWithinSaleWindow(date)) {
      this.rescheduleSlotsError.set('La fecha debe estar dentro de los próximos 7 días.');
      return;
    }

    const sequence = ++this.rescheduleSlotsSequence;
    this.rescheduleSlotsLoading.set(true);
    this.saleService.slots(ticket.rideId, date).subscribe({
      next: (slots) => {
        if (sequence !== this.rescheduleSlotsSequence) {
          return;
        }

        this.rescheduleSlotsLoading.set(false);
        this.rescheduleSlotsQueried.set(true);
        this.rescheduleSlots.set(slots);
        this.rescheduleSlotsContext.set({ rideId: ticket.rideId, date });
      },
      error: (error: unknown) => {
        if (sequence !== this.rescheduleSlotsSequence) {
          return;
        }

        this.rescheduleSlotsLoading.set(false);
        this.rescheduleSlotsQueried.set(false);
        this.rescheduleSlotsError.set(slotsErrorMessage(error));
        if (
          error instanceof HttpErrorResponse &&
          error.status === 400 &&
          (error.error as { title?: string } | null)?.title === 'Fecha fuera de ventana'
        ) {
          this.loadContext();
        }
      },
    });
  }

  protected isCurrentRescheduleSlot(ticket: SaleTicketSummary, slot: SaleSlot): boolean {
    const context = this.rescheduleSlotsContext();
    return (
      context !== null &&
      context.rideId === ticket.rideId &&
      context.date === ticket.usageDate &&
      slot.startTime === ticket.usageTime
    );
  }

  protected rescheduleSlotDisabled(ticket: SaleTicketSummary, slot: SaleSlot): boolean {
    return (
      this.rescheduleSaving() ||
      this.cancelSaving() ||
      slot.isPast ||
      slot.remaining === 0 ||
      this.isCurrentRescheduleSlot(ticket, slot)
    );
  }

  protected confirmReschedule(ticket: SaleTicketSummary, slot: SaleSlot): void {
    const saleId = this.findSaleIdForTicket(ticket.id);
    const context = this.rescheduleSlotsContext();
    if (saleId === null || context === null || this.rescheduleSlotDisabled(ticket, slot)) {
      return;
    }

    const actionSequence = ++this.ticketActionSequence;
    this.rescheduleSaving.set(true);
    this.clearTicketActionMessages();
    this.saleService
      .rescheduleTicket(saleId, ticket.id, {
        usageDate: context.date,
        usageTime: slot.startTime,
      })
      .subscribe({
        next: (updated) => {
          if (actionSequence !== this.ticketActionSequence) {
            return;
          }

          this.rescheduleSaving.set(false);
          this.replaceActionTicket(saleId, updated);
          this.rescheduleTicketId.set(null);
          const rescheduleSaleId = this.rescheduleSaleId();
          this.resetRescheduleSlots();
          this.setTicketActionSuccess(saleId, 'Ticket reprogramado.');
          this.restoreRescheduleFocus(rescheduleSaleId);
          this.rescheduleSaleId.set(null);
        },
        error: (error: unknown) => {
          if (actionSequence !== this.ticketActionSequence) {
            return;
          }

          this.rescheduleSaving.set(false);
          this.setTicketActionError(saleId, ticketActionErrorMessage(error));
        },
      });
  }

  protected requestCancelTicket(ticketId: string): void {
    if (this.rescheduleSaving() || this.cancelSaving()) {
      return;
    }

    this.lastCancelTrigger =
      document.activeElement instanceof HTMLElement ? document.activeElement : null;
    this.rescheduleTicketId.set(null);
    this.rescheduleSaleId.set(null);
    this.resetRescheduleSlots();
    this.confirmingCancelTicketId.set(ticketId);
    this.confirmingCancelSaleId.set(this.findSaleIdForTicket(ticketId));
    this.confirmingSaleId.set(null);
    this.confirmingSaleCancel.set(false);
    this.clearTicketActionMessages();
  }

  protected dismissCancelTicket(): void {
    if (!this.cancelSaving()) {
      const saleId = this.confirmingCancelSaleId();
      this.confirmingCancelTicketId.set(null);
      this.confirmingCancelSaleId.set(null);
      this.restoreCancelFocus(saleId);
    }
  }

  protected confirmCancelTicket(ticketId: string): void {
    const saleId = this.findSaleIdForTicket(ticketId);
    if (saleId === null || this.rescheduleSaving() || this.cancelSaving()) {
      return;
    }

    const actionSequence = ++this.ticketActionSequence;
    this.cancelSaving.set(true);
    this.clearTicketActionMessages();
    this.saleService.cancelTicket(saleId, ticketId).subscribe({
      next: (cancellation) => {
        if (actionSequence !== this.ticketActionSequence) {
          return;
        }

        this.cancelSaving.set(false);
        this.confirmingCancelTicketId.set(null);
        this.confirmingCancelSaleId.set(null);
        if (cancellation.saleCanceled) {
          this.clearActionSale(saleId);
          this.setTicketActionSuccess(saleId, 'Ticket cancelado. La venta quedó cancelada.');
        } else {
          this.removeActionTicket(saleId, ticketId, cancellation.totalAmount);
          this.setTicketActionSuccess(saleId, 'Ticket cancelado.');
        }

        this.restoreCancelFocus(saleId);
        this.loadHistory(false);
      },
      error: (error: unknown) => {
        if (actionSequence !== this.ticketActionSequence) {
          return;
        }

        this.cancelSaving.set(false);
        this.setTicketActionError(saleId, ticketActionErrorMessage(error));
      },
    });
  }

  protected requestCancelSale(saleId: string): void {
    if (this.rescheduleSaving() || this.cancelSaving()) {
      return;
    }

    this.lastCancelTrigger =
      document.activeElement instanceof HTMLElement ? document.activeElement : null;
    this.rescheduleTicketId.set(null);
    this.rescheduleSaleId.set(null);
    this.resetRescheduleSlots();
    this.confirmingCancelTicketId.set(null);
    this.confirmingCancelSaleId.set(saleId);
    this.confirmingSaleId.set(saleId);
    this.confirmingSaleCancel.set(true);
    this.clearTicketActionMessages();
  }

  protected dismissCancelSale(): void {
    if (!this.cancelSaving()) {
      const saleId = this.confirmingSaleId();
      this.confirmingSaleCancel.set(false);
      this.confirmingSaleId.set(null);
      this.confirmingCancelSaleId.set(null);
      this.restoreCancelFocus(saleId);
    }
  }

  protected confirmCancelSale(): void {
    const saleId = this.confirmingSaleId();
    if (saleId === null || this.rescheduleSaving() || this.cancelSaving()) {
      return;
    }

    const actionSequence = ++this.ticketActionSequence;
    this.cancelSaving.set(true);
    this.clearTicketActionMessages();
    this.saleService.cancelSale(saleId).subscribe({
      next: () => {
        if (actionSequence !== this.ticketActionSequence) {
          return;
        }

        this.cancelSaving.set(false);
        this.confirmingSaleCancel.set(false);
        this.confirmingSaleId.set(null);
        this.confirmingCancelSaleId.set(null);
        this.clearActionSale(saleId);
        this.setTicketActionSuccess(saleId, 'Venta cancelada.');
        this.restoreCancelFocus(saleId);
        this.loadHistory(false);
      },
      error: (error: unknown) => {
        if (actionSequence !== this.ticketActionSequence) {
          return;
        }

        this.cancelSaving.set(false);
        this.setTicketActionError(saleId, ticketActionErrorMessage(error));
      },
    });
  }

  protected canCancelSale(tickets: SaleTicketSummary[]): boolean {
    return tickets.length > 0 && tickets.every((ticket) => ticket.canCancel === true);
  }

  protected availableRemaining(slot: SaleSlot): number {
    const context = this.slotsContext();
    if (context === null) {
      return slot.remaining;
    }

    const inCart = this.cart().filter(
      (ticket) =>
        ticket.rideId === context.rideId &&
        ticket.usageDate === context.date &&
        ticket.usageTime === slot.startTime
    ).length;
    return Math.max(0, slot.remaining - inCart);
  }

  protected addSlot(slot: SaleSlot): void {
    const context = this.slotsContext();
    if (
      context === null ||
      slot.isPast ||
      slot.remaining === 0 ||
      this.availableRemaining(slot) === 0 ||
      this.saleSaving() ||
      this.rescheduleSaving() ||
      this.cancelSaving()
    ) {
      return;
    }

    if (this.cart().length >= MaxTicketsPerSale) {
      this.saleError.set(`La venta no debe superar ${MaxTicketsPerSale} tickets.`);
      return;
    }

    const ride = this.rides().find((candidate) => candidate.id === context.rideId);
    if (ride === undefined) {
      return;
    }

    this.cart.update((tickets) => [
      ...tickets,
      {
        rideId: context.rideId,
        rideName: ride.name,
        usageDate: context.date,
        usageTime: slot.startTime,
        unitPrice: ride.ticketPrice,
      },
    ]);
    const completedSaleId = this.completedSale()?.id;
    this.completedSale.set(null);
    this.clearActionStateForSaleIds(completedSaleId);
    this.saleSuccessMessage.set(null);
    this.saleError.set(null);
  }

  protected removeTicket(index: number): void {
    if (this.saleSaving() || this.rescheduleSaving() || this.cancelSaving()) {
      return;
    }

    this.cart.update((tickets) => tickets.filter((_, ticketIndex) => ticketIndex !== index));
    const completedSaleId = this.completedSale()?.id;
    this.completedSale.set(null);
    this.clearActionStateForSaleIds(completedSaleId);
    this.saleError.set(null);
  }

  protected clearCart(): void {
    if (this.saleSaving() || this.rescheduleSaving() || this.cancelSaving()) {
      return;
    }

    this.cart.set([]);
    const completedSaleId = this.completedSale()?.id;
    this.completedSale.set(null);
    this.clearActionStateForSaleIds(completedSaleId);
    this.saleError.set(null);
  }

  protected submitSale(): void {
    if (this.saleSaving() || this.rescheduleSaving() || this.cancelSaving()) {
      return;
    }

    const buyer = this.selectedBuyer();
    if (buyer === null) {
      this.saleError.set('Selecciona o registra un comprador.');
      return;
    }

    if (this.cart().length === 0) {
      this.saleError.set('Agrega al menos un ticket.');
      return;
    }

    const input: SaleInput = {
      buyerId: buyer.id,
      tickets: this.cart().map((ticket) => ({
        rideId: ticket.rideId,
        usageDate: ticket.usageDate,
        usageTime: ticket.usageTime,
      })),
    };
    this.saleSaving.set(true);
    this.saleError.set(null);
    this.saleSuccessMessage.set(null);
    this.saleService.create(input).subscribe({
      next: (sale) => {
        this.saleSaving.set(false);
        this.completedSale.set(sale);
        this.saleDetail.set(null);
        this.saleDetailError.set(null);
        this.lastOpenedSaleId.set(null);
        this.cart.set([]);
        this.saleSuccessMessage.set('Venta registrada.');
        this.clearTicketActionState();
        this.loadSlots();
        this.loadHistory(false);
        afterNextRender(() => this.saleSummaryTitle()?.nativeElement.focus(), {
          injector: this.injector,
        });
      },
      error: (error: unknown) => {
        this.saleSaving.set(false);
        this.saleError.set(saleErrorMessage(error));
      },
    });
  }

  protected selectBuyer(buyer: Buyer): void {
    if (this.saleSaving() || this.rescheduleSaving() || this.cancelSaving()) {
      return;
    }

    const completedSaleId = this.completedSale()?.id;
    this.selectedBuyer.set(buyer);
    this.completedSale.set(null);
    this.buyerSuccessMessage.set(null);
    this.saleSuccessMessage.set(null);
    this.errorMessage.set(null);
    this.clearActionStateForSaleIds(completedSaleId);
  }

  protected quickRegisterBuyer(): void {
    if (this.saving()) {
      return;
    }

    if (this.buyerForm.invalid) {
      this.errorMessage.set(null);
      this.buyerSuccessMessage.set(null);
      this.buyerForm.markAllAsTouched();
      this.focusFirstBuyerError();
      return;
    }

    const value = this.buyerForm.getRawValue();
    const input: BuyerInput = {
      firstName: value.firstName.trim(),
      lastName: value.lastName.trim(),
      documentNumber: value.documentNumber.trim(),
      email: value.email.trim() || null,
      phone: value.phone.trim() || null,
    };
    this.saving.set(true);
    this.errorMessage.set(null);
    this.buyerSuccessMessage.set(null);
    this.saleService.quickRegisterBuyer(input).subscribe({
      next: (buyer) => {
        this.saving.set(false);
        this.selectedBuyer.set(buyer);
        this.completedSale.set(null);
        this.saleSuccessMessage.set(null);
        this.buyerSuccessMessage.set('Comprador registrado.');
        this.buyerForm.reset({
          firstName: '',
          lastName: '',
          documentNumber: '',
          email: '',
          phone: '',
        });
      },
      error: (error: unknown) => {
        this.saving.set(false);
        this.errorMessage.set(buyerApiErrorMessage(error));
      },
    });
  }

  protected loadContext(): void {
    this.contextError.set(null);
    this.saleService.context().subscribe({
      next: (context: SaleContext) => {
        this.parkDate.set(context.parkDate);
        this.windowEndDate.set(context.windowEndDate);
        this.parkTimeZone.set(context.parkTimeZone ?? null);
        if (this.slotForm.controls.date.value.length === 0) {
          this.slotForm.controls.date.setValue(context.parkDate);
        }
      },
      error: () => {
        this.contextError.set('No se pudo cargar la fecha del parque. Intenta nuevamente.');
      },
    });
  }

  private loadHistory(showSearching = true): void {
    const sequence = this.beginLoad();
    if (!this.hasLoadedHistory) {
      this.historyLoading.set(true);
    } else if (showSearching) {
      this.historySearching.set(true);
    }

    this.historyError.set(null);
    this.saleService
      .listSales(this.historySearchTerm(), this.page(), this.pageSize())
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (result) => {
          if (!this.isCurrentLoad(sequence)) {
            return;
          }

          this.hasLoadedHistory = true;
          if (this.reconcilePage(result.totalCount)) {
            this.loadHistory(showSearching);
            return;
          }

          this.sales.set(result.items);
          this.historyLoading.set(false);
          this.historySearching.set(false);
        },
        error: () => {
          if (!this.isCurrentLoad(sequence)) {
            return;
          }

          this.historyLoading.set(false);
          this.historySearching.set(false);
          this.historyError.set('No se pudo cargar el historial de ventas. Intenta nuevamente.');
        },
      });
  }

  private loadRides(): void {
    this.ridesLoading.set(true);
    this.ridesError.set(null);
    this.saleService.rides().subscribe({
      next: (rides) => {
        this.rides.set(rides);
        this.ridesLoading.set(false);
      },
      error: () => {
        this.ridesLoading.set(false);
        this.ridesError.set('No se pudieron cargar tus atracciones. Intenta nuevamente.');
      },
    });
  }

  private searchBuyers(search: string): void {
    const sequence = ++this.searchSequence;
    this.searchTerm.set(search);
    this.searchError.set(null);
    if (search.length === 0) {
      this.buyers.set([]);
      this.searching.set(false);
      return;
    }

    this.searching.set(true);
    this.saleService.searchBuyers(search).subscribe({
      next: (buyers) => {
        if (sequence !== this.searchSequence) {
          return;
        }

        this.buyers.set(buyers);
        this.searching.set(false);
      },
      error: () => {
        if (sequence !== this.searchSequence) {
          return;
        }

        this.buyers.set([]);
        this.searching.set(false);
        this.searchError.set('No se pudieron buscar compradores. Intenta nuevamente.');
      },
    });
  }

  private focusFirstBuyerError(): void {
    const controls = this.buyerForm.controls;
    const fieldIds: { control: keyof typeof controls; id: string }[] = [
      { control: 'firstName', id: 'sales-buyer-first-name' },
      { control: 'lastName', id: 'sales-buyer-last-name' },
      { control: 'documentNumber', id: 'sales-buyer-document' },
      { control: 'email', id: 'sales-buyer-email' },
      { control: 'phone', id: 'sales-buyer-phone' },
    ];
    const invalidField = fieldIds.find((field) => controls[field.control].invalid);
    if (invalidField !== undefined) {
      const element = (this.elementRef.nativeElement as HTMLElement).querySelector<HTMLElement>(
        `#${invalidField.id}`
      );
      element?.focus();
    }
  }

  private findSaleIdForTicket(ticketId: string): string | null {
    const completed = this.completedSale();
    if (completed?.tickets.some((ticket) => ticket.id === ticketId)) {
      return completed.id;
    }

    const detail = this.saleDetail();
    if (detail?.tickets.some((ticket) => ticket.id === ticketId)) {
      return detail.id;
    }

    return null;
  }

  private findActionTicket(ticketId: string | null): SaleTicketSummary | null {
    if (ticketId === null) {
      return null;
    }

    return (
      this.completedSale()?.tickets.find((ticket) => ticket.id === ticketId) ??
      this.saleDetail()?.tickets.find((ticket) => ticket.id === ticketId) ??
      null
    );
  }

  private replaceActionTicket(saleId: string, updated: SaleTicketSummary): void {
    const completed = this.completedSale();
    if (completed?.id === saleId) {
      this.completedSale.set({
        ...completed,
        tickets: completed.tickets.map((ticket) => (ticket.id === updated.id ? updated : ticket)),
      });
    }

    const detail = this.saleDetail();
    if (detail?.id === saleId) {
      this.saleDetail.set({
        ...detail,
        tickets: detail.tickets.map((ticket) => (ticket.id === updated.id ? updated : ticket)),
      });
    }
  }

  private removeActionTicket(saleId: string, ticketId: string, totalAmount: number): void {
    const completed = this.completedSale();
    if (completed?.id === saleId) {
      this.completedSale.set({
        ...completed,
        totalAmount,
        tickets: completed.tickets.filter((ticket) => ticket.id !== ticketId),
      });
    }

    const detail = this.saleDetail();
    if (detail?.id === saleId) {
      this.saleDetail.set({
        ...detail,
        totalAmount,
        tickets: detail.tickets.filter((ticket) => ticket.id !== ticketId),
      });
    }
  }

  private clearActionSale(saleId: string): void {
    if (this.completedSale()?.id === saleId) {
      this.completedSale.set(null);
    }

    if (this.saleDetail()?.id === saleId) {
      this.saleDetail.set(null);
      this.saleDetailError.set(null);
      this.lastOpenedSaleId.set(null);
    }

    this.rescheduleTicketId.set(null);
    this.rescheduleSaleId.set(null);
    this.resetRescheduleSlots();
    this.confirmingCancelTicketId.set(null);
    this.confirmingCancelSaleId.set(null);
    this.confirmingSaleId.set(null);
    this.confirmingSaleCancel.set(false);
  }

  private resetRescheduleSlots(): void {
    this.rescheduleSlotsSequence++;
    this.rescheduleSlots.set([]);
    this.rescheduleSlotsContext.set(null);
    this.rescheduleSlotsQueried.set(false);
    this.rescheduleSlotsLoading.set(false);
    this.rescheduleSlotsError.set(null);
  }

  private setTicketActionSuccess(saleId: string, message: string): void {
    this.ticketActionSaleId.set(saleId);
    this.ticketActionError.set(null);
    this.ticketActionSuccess.set(message);
  }

  private setTicketActionError(saleId: string, message: string): void {
    this.ticketActionSaleId.set(saleId);
    this.ticketActionSuccess.set(null);
    this.ticketActionError.set(message);
  }

  private clearTicketActionMessages(): void {
    this.ticketActionSaleId.set(null);
    this.ticketActionSuccess.set(null);
    this.ticketActionError.set(null);
  }

  private restoreRescheduleFocus(saleId: string | null): void {
    const trigger = this.lastRescheduleTrigger;
    this.lastRescheduleTrigger = null;
    afterNextRender(
      () => {
        if (trigger?.isConnected) {
          trigger.focus();
          return;
        }

        this.focusActionPane(saleId);
      },
      { injector: this.injector }
    );
  }

  private restoreCancelFocus(saleId: string | null): void {
    const trigger = this.lastCancelTrigger;
    this.lastCancelTrigger = null;
    afterNextRender(
      () => {
        if (trigger?.isConnected) {
          trigger.focus();
          return;
        }

        this.focusActionPane(saleId);
      },
      { injector: this.injector }
    );
  }

  private focusActionPane(saleId: string | null): void {
    const root = this.elementRef.nativeElement as HTMLElement;
    const selector =
      saleId !== null && this.saleDetail()?.id === saleId
        ? '[data-testid="sale-detail-title"]'
        : '[data-testid="sale-summary"] h3';
    root.querySelector<HTMLElement>(selector)?.focus();
  }

  private clearActionStateForSaleIds(...saleIds: (string | null | undefined)[]): void {
    const targetIds = new Set(
      saleIds.filter((saleId): saleId is string => typeof saleId === 'string')
    );
    if (targetIds.size === 0) {
      return;
    }

    const actionSaleIds = [
      this.rescheduleSaleId(),
      this.confirmingCancelSaleId(),
      this.ticketActionSaleId(),
      this.confirmingSaleId(),
    ].filter((saleId): saleId is string => saleId !== null);
    if (actionSaleIds.some((saleId) => targetIds.has(saleId))) {
      this.clearTicketActionState();
    }
  }

  protected hasTicketActionPane(): boolean {
    const saleId = this.ticketActionSaleId();
    if (saleId === null) {
      return true;
    }

    return this.completedSale()?.id === saleId || this.saleDetail()?.id === saleId;
  }

  private clearTicketActionState(): void {
    this.ticketActionSequence++;
    this.rescheduleSaving.set(false);
    this.cancelSaving.set(false);
    this.clearTicketActionMessages();
    this.rescheduleTicketId.set(null);
    this.rescheduleSaleId.set(null);
    this.resetRescheduleSlots();
    this.confirmingCancelTicketId.set(null);
    this.confirmingCancelSaleId.set(null);
    this.confirmingSaleId.set(null);
    this.confirmingSaleCancel.set(false);
    this.lastRescheduleTrigger = null;
    this.lastCancelTrigger = null;
  }

  private clearSlots(): void {
    this.slotsSequence++;
    this.slots.set([]);
    this.slotsContext.set(null);
    this.slotsQueried.set(false);
    this.slotsError.set(null);
    this.slotsLoading.set(false);
  }

  private cancelPendingSearch(): void {
    if (this.searchTimer !== undefined) {
      clearTimeout(this.searchTimer);
      this.searchTimer = undefined;
    }
  }

  private cancelPendingHistorySearch(): void {
    if (this.historySearchTimer !== undefined) {
      clearTimeout(this.historySearchTimer);
      this.historySearchTimer = undefined;
    }
  }

  private getSaleDateFormatter(timeZone: string): Intl.DateTimeFormat {
    if (this.saleDateFormatter === null || this.saleDateFormatterTimeZone !== timeZone) {
      this.saleDateFormatter = new Intl.DateTimeFormat('es-MX', {
        day: '2-digit',
        month: '2-digit',
        year: 'numeric',
        hour: '2-digit',
        minute: '2-digit',
        hourCycle: 'h23',
        timeZone,
      });
      this.saleDateFormatterTimeZone = timeZone;
    }

    return this.saleDateFormatter;
  }

  private setPortalChromeInert(active: boolean): void {
    document
      .querySelectorAll<HTMLElement>('app-portal-shell .topbar, app-portal-shell .workspace > nav')
      .forEach((element) => {
        if (active) {
          element.setAttribute('inert', '');
        } else {
          element.removeAttribute('inert');
        }
      });
  }

  private showVouchers(vouchers: Voucher[]): void {
    this.lastVoucherTrigger =
      document.activeElement instanceof HTMLElement ? document.activeElement : null;
    this.voucherPreview.set(vouchers);
    afterNextRender(() => this.voucherPreviewTitle()?.nativeElement.focus(), {
      injector: this.injector,
    });
  }

  private toVoucher(ticket: SaleTicketSummary, buyer: Buyer): Voucher {
    return {
      ticketCode: ticket.ticketCode,
      rideName: ticket.rideName,
      buyerName: `${buyer.firstName} ${buyer.lastName}`,
      buyerDocumentNumber: buyer.documentNumber,
      usageDate: ticket.usageDate,
      usageTime: ticket.usageTime,
      unitPrice: ticket.unitPrice,
    };
  }
}

const MaxTicketsPerSale = 50;

interface CartTicket {
  rideId: string;
  rideName: string;
  usageDate: string;
  usageTime: string;
  unitPrice: number;
}

interface SlotsContext {
  rideId: string;
  date: string;
}

interface RescheduleSlotsContext {
  rideId: string;
  date: string;
}

function slotsErrorMessage(error: unknown): string {
  if (error instanceof HttpErrorResponse) {
    const problem = error.error as { detail?: string; title?: string } | null;
    if (error.status === 400 && problem?.title === 'Fecha fuera de ventana') {
      return 'La fecha del parque cambió. ' + 'Selecciona una fecha dentro de la ventana vigente.';
    }

    return problem?.detail ?? 'No se pudieron cargar las franjas. Intenta nuevamente.';
  }

  return 'No se pudieron cargar las franjas. Intenta nuevamente.';
}

function ticketActionErrorMessage(error: unknown): string {
  if (error instanceof HttpErrorResponse) {
    const problem = error.error as {
      detail?: string;
      errors?: Record<string, string[]>;
    } | null;
    const firstError = problem?.errors ? Object.values(problem.errors).flat()[0] : undefined;
    return firstError ?? problem?.detail ?? 'No se pudo completar la acción. Intenta nuevamente.';
  }

  return 'No se pudo completar la acción. Intenta nuevamente.';
}

function saleErrorMessage(error: unknown): string {
  if (error instanceof HttpErrorResponse) {
    const problem = error.error as {
      detail?: string;
      errors?: Record<string, string[]>;
    } | null;
    const firstError = problem?.errors ? Object.values(problem.errors).flat()[0] : undefined;
    return firstError ?? problem?.detail ?? 'No se pudo registrar la venta.';
  }

  return 'No se pudo registrar la venta. Intenta nuevamente.';
}

function saleDetailErrorMessage(error: unknown): string {
  if (error instanceof HttpErrorResponse) {
    const detail = (error.error as { detail?: string } | null)?.detail;
    if (error.status === 403) {
      return detail ?? 'No tienes acceso a esta venta.';
    }

    if (error.status === 404) {
      return detail ?? 'La venta no existe o fue cancelada.';
    }
  }

  return 'No se pudo cargar el detalle de la venta. Intenta nuevamente.';
}
