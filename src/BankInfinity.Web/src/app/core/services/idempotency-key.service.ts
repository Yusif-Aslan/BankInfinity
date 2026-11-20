import { Injectable } from '@angular/core';

@Injectable({ providedIn: 'root' })
export class IdempotencyKeyService {
  generate(): string {
    return crypto.randomUUID();
  }
}
