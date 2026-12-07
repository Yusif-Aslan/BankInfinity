import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { App } from './app';
import { AppBootstrapService } from './core/services/app-bootstrap.service';
import { BackendStatus, BackendStatusStore } from './core/state/backend-status.store';

describe('App', () => {
  let bootstrapService: jasmine.SpyObj<AppBootstrapService>;

  beforeEach(async () => {
    bootstrapService = jasmine.createSpyObj<AppBootstrapService>('AppBootstrapService', [
      'retry',
      'whenInitiallySettled',
    ]);
    bootstrapService.retry.and.resolveTo();
    bootstrapService.whenInitiallySettled.and.resolveTo();

    await TestBed.configureTestingModule({
      imports: [App],
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: AppBootstrapService, useValue: bootstrapService },
      ],
    }).compileComponents();
  });

  function render(status: BackendStatus): HTMLElement {
    TestBed.inject(BackendStatusStore).setStatus(status);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }

  it('should create the app', () => {
    const fixture = TestBed.createComponent(App);
    expect(fixture.componentInstance).toBeTruthy();
  });

  it('should show the connecting state while the backend is being checked', () => {
    const compiled = render('checking');
    expect(compiled.textContent).toContain('Connecting…');
  });

  it('should show the wake-up notice while the backend is waking', () => {
    const compiled = render('waking');
    expect(compiled.querySelector('h1')?.textContent).toContain('Waking up the server');
  });

  it('should offer a retry when the backend is unreachable', () => {
    const compiled = render('unreachable');
    expect(compiled.querySelector('h1')?.textContent).toContain("Can't reach the server");

    compiled.querySelector<HTMLButtonElement>('button')?.click();

    expect(bootstrapService.retry).toHaveBeenCalledTimes(1);
  });
});
