import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { TransferFundsRequest, TransferResultDto } from '../models/transfer.model';

@Injectable({ providedIn: 'root' })
export class TransferService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiBaseUrl}/transfers`;

  transfer(request: TransferFundsRequest, idempotencyKey: string): Observable<TransferResultDto> {
    return this.http.post<TransferResultDto>(this.baseUrl, request, {
      headers: { 'Idempotency-Key': idempotencyKey },
    });
  }
}
