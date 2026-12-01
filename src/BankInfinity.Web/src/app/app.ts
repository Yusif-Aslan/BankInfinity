import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { LucideLoaderCircle, LucideRefreshCw, LucideTriangleAlert } from '@lucide/angular';
import { ChatDrawerComponent } from './features/chat-assistant/chat-drawer/chat-drawer.component';
import { AppBootstrapService } from './core/services/app-bootstrap.service';
import { AuthStore } from './core/state/auth.store';
import { BackendStatusStore } from './core/state/backend-status.store';
import { AppFooterComponent } from './shared/components/app-footer/app-footer.component';
import { GlassCardComponent } from './shared/components/glass-card/glass-card.component';
import { ToastContainerComponent } from './shared/components/toast-container/toast-container.component';

@Component({
  selector: 'app-root',
  standalone: true,
  imports: [
    RouterOutlet,
    AppFooterComponent,
    GlassCardComponent,
    ToastContainerComponent,
    ChatDrawerComponent,
    LucideLoaderCircle,
    LucideRefreshCw,
    LucideTriangleAlert,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './app.html',
})
export class App {
  private readonly statusStore = inject(BackendStatusStore);
  private readonly bootstrapService = inject(AppBootstrapService);
  protected readonly authStore = inject(AuthStore);

  protected readonly status = this.statusStore.status;
  protected readonly retrying = signal(false);

  protected async retry(): Promise<void> {
    this.retrying.set(true);
    try {
      await this.bootstrapService.retry();
    } finally {
      this.retrying.set(false);
    }
  }
}
