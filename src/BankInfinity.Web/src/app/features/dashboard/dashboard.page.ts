import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { LucideArrowLeftRight, LucideLogOut, LucidePlus, LucideShieldCheck } from '@lucide/angular';
import { AccountsStore } from '../../core/state/accounts.store';
import { AuthStore } from '../../core/state/auth.store';
import { CardsStore } from '../../core/state/cards.store';
import { GlassCardComponent } from '../../shared/components/glass-card/glass-card.component';
import { SkeletonComponent } from '../../shared/components/skeleton/skeleton.component';
import { AccountCardWidgetComponent } from './account-card-widget/account-card-widget.component';
import { CardsSectionComponent } from './cards-section/cards-section.component';
import { OpenAccountModalComponent } from './quick-actions/open-account-modal/open-account-modal.component';
import { TransferFundsModalComponent } from './quick-actions/transfer-funds-modal/transfer-funds-modal.component';
import { TransactionHistoryComponent } from './transaction-history/transaction-history.component';

@Component({
  selector: 'app-dashboard-page',
  standalone: true,
  imports: [
    RouterLink,
    GlassCardComponent,
    SkeletonComponent,
    AccountCardWidgetComponent,
    TransferFundsModalComponent,
    OpenAccountModalComponent,
    TransactionHistoryComponent,
    CardsSectionComponent,
    LucideLogOut,
    LucideArrowLeftRight,
    LucidePlus,
    LucideShieldCheck,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './dashboard.page.html',
})
export class DashboardPage {
  private readonly authStore = inject(AuthStore);
  private readonly router = inject(Router);
  protected readonly accountsStore = inject(AccountsStore);
  private readonly cardsStore = inject(CardsStore);

  protected readonly currentUser = this.authStore.currentUser;
  protected readonly isAdmin = this.authStore.isAdmin;
  protected readonly hasAccounts = computed(() => this.accountsStore.accounts().length > 0);

  protected readonly transferModalOpen = signal(false);
  protected readonly openAccountModalOpen = signal(false);

  constructor() {
    if (!this.accountsStore.loaded()) {
      void this.accountsStore.load();
    }
    // Always refreshed: the per-account card counts gate the Issue card action.
    void this.cardsStore.load().catch(() => {
      // error.interceptor already toasted the failure.
    });
  }

  protected async logout(): Promise<void> {
    await this.authStore.logout();
    await this.router.navigateByUrl('/login');
  }
}
