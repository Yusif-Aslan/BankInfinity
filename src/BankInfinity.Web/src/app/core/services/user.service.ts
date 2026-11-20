import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { RegisterUserRequest, RegisterUserResultDto, VerifyEmailRequest } from '../models/auth.model';
import { PagedResult } from '../models/pagination.model';
import { UserDto } from '../models/user.model';

@Injectable({ providedIn: 'root' })
export class UserService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiBaseUrl}/users`;

  register(request: RegisterUserRequest): Observable<RegisterUserResultDto> {
    return this.http.post<RegisterUserResultDto>(`${this.baseUrl}/register`, request);
  }

  verifyEmail(request: VerifyEmailRequest): Observable<void> {
    return this.http.post<void>(`${this.baseUrl}/verify-email`, request);
  }

  getById(userId: string): Observable<UserDto> {
    return this.http.get<UserDto>(`${this.baseUrl}/${userId}`);
  }

  approveKyc(userId: string): Observable<void> {
    return this.http.post<void>(`${this.baseUrl}/${userId}/approve-kyc`, {});
  }

  list(page: number, pageSize: number, search?: string): Observable<PagedResult<UserDto>> {
    let params = new HttpParams().set('page', page).set('pageSize', pageSize);
    if (search) {
      params = params.set('search', search);
    }
    return this.http.get<PagedResult<UserDto>>(this.baseUrl, { params });
  }
}
