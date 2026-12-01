import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { LucideBot, LucideSend, LucideX } from '@lucide/angular';
import { marked } from 'marked';
import { firstValueFrom } from 'rxjs';
import { ApiError } from '../../../core/http/api-error';
import { ChatMessageDto } from '../../../core/models/chat-assistant.model';
import { ChatAssistantService } from '../../../core/services/chat-assistant.service';
import { resolveErrorMessage } from '../../../core/services/error-message.registry';
import { UiStore } from '../../../core/state/ui.store';

interface ChatBubble {
  role: 'user' | 'assistant';
  html: string;
}

const HISTORY_LIMIT = 10;

@Component({
  selector: 'app-chat-drawer',
  standalone: true,
  imports: [ReactiveFormsModule, LucideBot, LucideSend, LucideX],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './chat-drawer.component.html',
})
export class ChatDrawerComponent {
  private readonly chatAssistantService = inject(ChatAssistantService);
  protected readonly uiStore = inject(UiStore);

  protected readonly questionControl = new FormControl('', { nonNullable: true });
  protected readonly sending = signal(false);
  protected readonly isFallback = signal(false);

  private readonly messages = signal<ChatMessageDto[]>([]);
  protected readonly bubbles = computed<ChatBubble[]>(() =>
    this.messages().map((message) => ({ role: message.role, html: this.renderMarkdown(message.content) })),
  );

  protected toggle(): void {
    this.uiStore.toggleChatDrawer();
  }

  protected async send(): Promise<void> {
    const question = this.questionControl.value.trim();
    if (!question || this.sending()) {
      return;
    }

    // History is the buffer BEFORE this question, capped at the last 10 — trims the oldest
    // turns, never the newest, to stay within the backend's limit.
    const history = this.messages().slice(-HISTORY_LIMIT);
    this.messages.update((current) => [...current, { role: 'user', content: question }]);
    this.questionControl.setValue('');
    this.sending.set(true);

    try {
      const reply = await firstValueFrom(this.chatAssistantService.ask({ question, history }));
      this.messages.update((current) => [...current, { role: 'assistant', content: reply.reply }]);
      this.isFallback.set(reply.isFallback);
    } catch (error) {
      this.messages.update((current) => [...current, { role: 'assistant', content: this.describeError(error) }]);
      this.isFallback.set(false);
    } finally {
      this.sending.set(false);
    }
  }

  protected onKeydown(event: KeyboardEvent): void {
    if (event.key === 'Enter' && !event.shiftKey) {
      event.preventDefault();
      void this.send();
    }
  }

  private describeError(error: unknown): string {
    if (error instanceof ApiError) {
      return resolveErrorMessage(error.code, error.message, error.retryAfterSeconds).body;
    }
    return 'Something went wrong. Please try again.';
  }

  // Angular's [innerHTML] binding auto-sanitizes plain strings — deliberately not using
  // DomSanitizer.bypassSecurityTrustHtml, which would skip that sanitization entirely.
  private renderMarkdown(content: string): string {
    return marked.parse(content, { async: false });
  }
}
