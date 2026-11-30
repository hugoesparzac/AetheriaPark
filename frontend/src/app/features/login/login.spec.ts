import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { vi } from 'vitest';
import { Login } from './login';

describe('Login', () => {
  it('loginComponent_navigatesToPortal_onSuccessfulSignIn', async () => {
    // Arrange
    const navigate = vi.fn().mockResolvedValue(true);
    TestBed.configureTestingModule({
      imports: [Login],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: Router, useValue: { navigate } },
      ],
    });
    const fixture = TestBed.createComponent(Login);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);

    setInputValue(fixture.nativeElement, '#username', 'admin');
    setInputValue(fixture.nativeElement, '#password', 'ChangeMe123!');
    const form = fixture.nativeElement.querySelector('form') as HTMLFormElement;

    // Act
    form.dispatchEvent(new Event('submit'));
    const request = httpMock.expectOne('/api/auth/login');
    request.flush({
      token: createValidToken(),
      employeeName: 'Ada Lovelace',
      role: 'Admin',
    });
    await fixture.whenStable();

    // Assert
    expect(request.request.method).toBe('POST');
    expect(navigate).toHaveBeenCalledWith(['/portal']);
    httpMock.verify();
  });

  it('loginComponent_showsSpanishGenericError_whenCredentialsAreRejected', async () => {
    // Arrange
    const navigate = vi.fn().mockResolvedValue(true);
    TestBed.configureTestingModule({
      imports: [Login],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: Router, useValue: { navigate } },
      ],
    });
    const fixture = TestBed.createComponent(Login);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);

    setInputValue(fixture.nativeElement, '#username', 'unknown');
    setInputValue(fixture.nativeElement, '#password', 'wrong-password');
    const form = fixture.nativeElement.querySelector('form') as HTMLFormElement;

    // Act
    form.dispatchEvent(new Event('submit'));
    const request = httpMock.expectOne('/api/auth/login');
    request.flush(
      { title: 'Credenciales inválidas', detail: 'Usuario o contraseña incorrectos.' },
      { status: 401, statusText: 'Unauthorized' }
    );
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    const alert = fixture.nativeElement.querySelector('[role="alert"]') as HTMLElement;
    expect(alert.textContent).toContain('Usuario o contraseña incorrectos.');
    expect(navigate).not.toHaveBeenCalled();
    httpMock.verify();
  });

  it('loginComponent_showsConnectionError_whenServerFails', async () => {
    // Arrange
    const navigate = vi.fn().mockResolvedValue(true);
    TestBed.configureTestingModule({
      imports: [Login],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: Router, useValue: { navigate } },
      ],
    });
    const fixture = TestBed.createComponent(Login);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);

    setInputValue(fixture.nativeElement, '#username', 'admin');
    setInputValue(fixture.nativeElement, '#password', 'ChangeMe123!');
    const form = fixture.nativeElement.querySelector('form') as HTMLFormElement;

    // Act
    form.dispatchEvent(new Event('submit'));
    const request = httpMock.expectOne('/api/auth/login');
    request.flush({ title: 'Server error' }, { status: 500, statusText: 'Internal Server Error' });
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    const alert = fixture.nativeElement.querySelector('[role="alert"]') as HTMLElement;
    expect(alert.textContent).toContain('No se pudo conectar con el servidor. Intenta nuevamente.');
    expect(navigate).not.toHaveBeenCalled();
    httpMock.verify();
  });

  it('loginComponent_showsRateLimitError_whenTooManyAttempts', async () => {
    // Arrange
    const navigate = vi.fn().mockResolvedValue(true);
    TestBed.configureTestingModule({
      imports: [Login],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: Router, useValue: { navigate } },
      ],
    });
    const fixture = TestBed.createComponent(Login);
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);

    setInputValue(fixture.nativeElement, '#username', 'admin');
    setInputValue(fixture.nativeElement, '#password', 'wrong-password');
    const form = fixture.nativeElement.querySelector('form') as HTMLFormElement;

    // Act
    form.dispatchEvent(new Event('submit'));
    const request = httpMock.expectOne('/api/auth/login');
    request.flush(
      { title: 'Demasiados intentos' },
      { status: 429, statusText: 'Too Many Requests' }
    );
    await fixture.whenStable();
    fixture.detectChanges();

    // Assert
    const alert = fixture.nativeElement.querySelector('[role="alert"]') as HTMLElement;
    expect(alert.textContent).toContain(
      'Demasiados intentos. Espera un minuto antes de volver a intentar.'
    );
    expect(navigate).not.toHaveBeenCalled();
    httpMock.verify();
  });
});

function setInputValue(root: HTMLElement, selector: string, value: string): void {
  const input = root.querySelector(selector) as HTMLInputElement;
  input.value = value;
  input.dispatchEvent(new Event('input'));
}

function createValidToken(): string {
  const payload = btoa(JSON.stringify({ exp: Math.floor(Date.now() / 1000) + 60 * 60 }));
  return `header.${payload}.signature`;
}
