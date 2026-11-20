import { Injectable, signal } from '@angular/core';

export type ToastSeverity = 'success' | 'warning' | 'danger' | 'info';

export interface Toast {
  id: number;
  severity: ToastSeverity;
  title: string;
  message?: string;
}

const AUTO_DISMISS_MS = 5000;

@Injectable({ providedIn: 'root' })
export class ToastService {
  private readonly nextId = { value: 1 };
  private readonly timers = new Map<number, ReturnType<typeof setTimeout>>();

  readonly toasts = signal<Toast[]>([]);

  show(severity: ToastSeverity, title: string, message?: string): number {
    const id = this.nextId.value++;
    this.toasts.update((current) => [...current, { id, severity, title, message }]);
    this.scheduleDismiss(id);
    return id;
  }

  success(title: string, message?: string): number {
    return this.show('success', title, message);
  }

  warning(title: string, message?: string): number {
    return this.show('warning', title, message);
  }

  danger(title: string, message?: string): number {
    return this.show('danger', title, message);
  }

  info(title: string, message?: string): number {
    return this.show('info', title, message);
  }

  dismiss(id: number): void {
    this.clearTimer(id);
    this.toasts.update((current) => current.filter((toast) => toast.id !== id));
  }

  pause(id: number): void {
    this.clearTimer(id);
  }

  resume(id: number): void {
    if (this.toasts().some((toast) => toast.id === id)) {
      this.scheduleDismiss(id);
    }
  }

  private scheduleDismiss(id: number): void {
    this.clearTimer(id);
    this.timers.set(
      id,
      setTimeout(() => this.dismiss(id), AUTO_DISMISS_MS),
    );
  }

  private clearTimer(id: number): void {
    const timer = this.timers.get(id);
    if (timer) {
      clearTimeout(timer);
      this.timers.delete(id);
    }
  }
}
