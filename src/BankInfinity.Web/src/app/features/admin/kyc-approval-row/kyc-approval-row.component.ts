import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, input, output, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { USER_ROLE_LABEL, USER_STATUS_DISPLAY } from '../../../core/models/enum-display';
import { UserStatus } from '../../../core/models/enums';
import { UserDto } from '../../../core/models/user.model';
import { UserService } from '../../../core/services/user.service';
import { ToastService } from '../../../core/services/toast.service';

// Attribute selector on `tr` so this component IS a real <tr> element — a plain custom-element
// tag as a direct <table> child gets relocated by the browser's HTML table parser.
@Component({
  selector: 'tr[app-kyc-approval-row]',
  standalone: true,
  imports: [DatePipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './kyc-approval-row.component.html',
})
export class KycApprovalRowComponent {
  private readonly userService = inject(UserService);
  private readonly toastService = inject(ToastService);

  readonly user = input.required<UserDto>();
  readonly approved = output<string>();

  protected readonly approving = signal(false);
  protected readonly canApprove = computed(() => this.user().status === UserStatus.PendingKyc);
  protected readonly roleLabel = computed(() => USER_ROLE_LABEL[this.user().role]);
  protected readonly statusDisplay = computed(() => USER_STATUS_DISPLAY[this.user().status]);

  protected async approve(): Promise<void> {
    const user = this.user();
    this.approving.set(true);
    try {
      await firstValueFrom(this.userService.approveKyc(user.id));
      this.toastService.success('KYC approved', `${user.fullName} is now active.`);
      this.approved.emit(user.id);
    } catch {
      // error.interceptor already toasted the failure.
    } finally {
      this.approving.set(false);
    }
  }
}
