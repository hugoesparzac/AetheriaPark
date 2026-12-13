import { AbstractControl, ValidationErrors } from '@angular/forms';

export function trimmedRequired(control: AbstractControl): ValidationErrors | null {
  const value = (control.value as string | null) ?? '';
  return value.trim().length > 0 ? null : { blank: true };
}

export function trimmedMaxLength(maxLength: number) {
  return (control: AbstractControl): ValidationErrors | null => {
    const value = (control.value as string | null) ?? '';
    return value.trim().length <= maxLength ? null : { trimmedMaxLength: true };
  };
}

export function trimmedEmail(control: AbstractControl): ValidationErrors | null {
  const value = ((control.value as string | null) ?? '').trim();
  if (value.length === 0) {
    return null;
  }

  const atIndex = value.lastIndexOf('@');
  const host = atIndex > 0 ? value.slice(atIndex + 1) : '';
  const isValid =
    /^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(value) &&
    !value.endsWith('.') &&
    atIndex === value.indexOf('@') &&
    !host.startsWith('[');
  return isValid ? null : { email: true };
}
