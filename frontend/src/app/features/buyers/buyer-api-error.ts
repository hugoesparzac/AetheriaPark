import { HttpErrorResponse } from '@angular/common/http';

export function buyerApiErrorMessage(error: unknown): string {
  if (error instanceof HttpErrorResponse) {
    if (error.status === 404) {
      const detail = (error.error as { detail?: string } | null)?.detail;
      return detail ?? 'El comprador ya no existe.';
    }

    if (error.status === 409) {
      const detail = (error.error as { detail?: string } | null)?.detail;
      return detail ?? 'No se pudo guardar el comprador por un conflicto de datos.';
    }

    if (error.status === 400) {
      const problem = error.error as {
        detail?: string;
        errors?: Record<string, string[]>;
      } | null;
      const firstError = problem?.errors ? Object.values(problem.errors).flat()[0] : undefined;
      return firstError ?? problem?.detail ?? 'Revisa los datos del formulario.';
    }
  }

  return 'No se pudo guardar el comprador. Intenta nuevamente.';
}
