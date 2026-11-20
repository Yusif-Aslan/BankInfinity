import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { AskAssistantRequest, AssistantReplyDto } from '../models/chat-assistant.model';

@Injectable({ providedIn: 'root' })
export class ChatAssistantService {
  private readonly http = inject(HttpClient);

  // No Idempotency-Key — this endpoint moves no money.
  ask(request: AskAssistantRequest): Observable<AssistantReplyDto> {
    return this.http.post<AssistantReplyDto>(`${environment.apiBaseUrl}/chat-assistant/ask`, request);
  }
}
