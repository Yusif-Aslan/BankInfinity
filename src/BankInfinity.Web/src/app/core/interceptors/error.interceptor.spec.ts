import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { ApiError } from '../http/api-error';
import { AuthStore } from '../state/auth.store';
import { errorInterceptor } from './error.interceptor';

describe('errorInterceptor', () => {
  let http: HttpClient;
  let httpTesting: HttpTestingController;
  let clearSession: jasmine.Spy;
  let navigateByUrl: jasmine.Spy;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(withInterceptors([errorInterceptor])),
        provideHttpClientTesting(),
      ],
    });

    http = TestBed.inject(HttpClient);
    httpTesting = TestBed.inject(HttpTestingController);
    clearSession = spyOn(TestBed.inject(AuthStore), 'clearSession');
    navigateByUrl = spyOn(TestBed.inject(Router), 'navigateByUrl').and.resolveTo(true);
  });

  afterEach(() => httpTesting.verify());

  async function failWith401(url: string, code: string): Promise<ApiError> {
    const request = firstValueFrom(http.post(url, {}));
    httpTesting
      .expectOne(url)
      .flush({ status: 401, title: code, detail: 'Unauthorized.' }, { status: 401, statusText: 'Unauthorized' });

    try {
      await request;
    } catch (error) {
      return error as ApiError;
    }
    throw new Error('Expected the request to fail.');
  }

  it('keeps the session when a step-up password is rejected', async () => {
    const error = await failWith401('/api/cards/1/reveal', 'user.invalid_credentials');

    expect(error.code).toBe('user.invalid_credentials');
    expect(clearSession).not.toHaveBeenCalled();
    expect(navigateByUrl).not.toHaveBeenCalled();
  });

  it('ends the session and redirects to login on any other 401', async () => {
    const error = await failWith401('/api/cards', 'common.unauthorized');

    expect(error.code).toBe('common.unauthorized');
    expect(clearSession).toHaveBeenCalledTimes(1);
    expect(navigateByUrl).toHaveBeenCalledOnceWith('/login');
  });
});
