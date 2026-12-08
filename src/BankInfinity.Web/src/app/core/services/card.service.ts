import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { CardDto, RevealCardRequest, RevealedCardDto } from '../models/card.model';

@Injectable({ providedIn: 'root' })
export class CardService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiBaseUrl}/cards`;

  listMine(): Observable<CardDto[]> {
    return this.http.get<CardDto[]>(this.baseUrl);
  }

  issue(accountId: string): Observable<CardDto> {
    return this.http.post<CardDto>(`${environment.apiBaseUrl}/accounts/${accountId}/cards`, {});
  }

  reveal(cardId: string, request: RevealCardRequest): Observable<RevealedCardDto> {
    return this.http.post<RevealedCardDto>(`${this.baseUrl}/${cardId}/reveal`, request);
  }

  freeze(cardId: string): Observable<void> {
    return this.http.post<void>(`${this.baseUrl}/${cardId}/freeze`, {});
  }

  unfreeze(cardId: string): Observable<void> {
    return this.http.post<void>(`${this.baseUrl}/${cardId}/unfreeze`, {});
  }

  terminate(cardId: string): Observable<void> {
    return this.http.post<void>(`${this.baseUrl}/${cardId}/terminate`, {});
  }
}
