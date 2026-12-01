import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import {
  AccountBalanceDto,
  AccountDto,
  AccountLookupDto,
  DepositFundsRequest,
  OpenAccountRequest,
} from '../models/account.model';
import { TransactionDto } from '../models/transaction.model';

@Injectable({ providedIn: 'root' })
export class AccountService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiBaseUrl}/accounts`;

  open(request: OpenAccountRequest): Observable<AccountDto> {
    return this.http.post<AccountDto>(this.baseUrl, request);
  }

  freeze(accountId: string): Observable<void> {
    return this.http.post<void>(`${this.baseUrl}/${accountId}/freeze`, {});
  }

  unfreeze(accountId: string): Observable<void> {
    return this.http.post<void>(`${this.baseUrl}/${accountId}/unfreeze`, {});
  }

  close(accountId: string): Observable<void> {
    return this.http.post<void>(`${this.baseUrl}/${accountId}/close`, {});
  }

  getBalance(accountId: string): Observable<AccountBalanceDto> {
    return this.http.get<AccountBalanceDto>(`${this.baseUrl}/${accountId}/balance`);
  }

  listMine(): Observable<AccountDto[]> {
    return this.http.get<AccountDto[]>(`${this.baseUrl}/mine`);
  }

  lookup(accountNumber: string): Observable<AccountLookupDto> {
    return this.http.get<AccountLookupDto>(`${this.baseUrl}/lookup`, {
      params: new HttpParams().set('accountNumber', accountNumber),
    });
  }

  /** Admin only. */
  deposit(accountId: string, request: DepositFundsRequest, idempotencyKey: string): Observable<TransactionDto> {
    return this.http.post<TransactionDto>(`${this.baseUrl}/${accountId}/deposits`, request, {
      headers: { 'Idempotency-Key': idempotencyKey },
    });
  }
}
