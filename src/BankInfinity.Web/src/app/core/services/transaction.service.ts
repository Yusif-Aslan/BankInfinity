import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { CursorPagedResult } from '../models/pagination.model';
import { CreateCardTransactionRequest, TransactionDto } from '../models/transaction.model';

@Injectable({ providedIn: 'root' })
export class TransactionService {
  private readonly http = inject(HttpClient);

  private accountUrl(accountId: string): string {
    return `${environment.apiBaseUrl}/accounts/${accountId}/transactions`;
  }

  listForAccount(
    accountId: string,
    cursor: string | null,
    limit: number,
  ): Observable<CursorPagedResult<TransactionDto>> {
    let params = new HttpParams().set('limit', limit);
    if (cursor) {
      params = params.set('cursor', cursor);
    }
    return this.http.get<CursorPagedResult<TransactionDto>>(this.accountUrl(accountId), { params });
  }

  createCardTransaction(
    accountId: string,
    request: CreateCardTransactionRequest,
    idempotencyKey: string,
  ): Observable<TransactionDto> {
    return this.http.post<TransactionDto>(this.accountUrl(accountId), request, {
      headers: { 'Idempotency-Key': idempotencyKey },
    });
  }
}
