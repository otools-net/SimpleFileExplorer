import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Title } from '@angular/platform-browser';
import { Router } from '@angular/router';
import { Api, ApiError } from '../core/api/api.service';
import { ConfigService } from '../core/config.service';
import { ToastService } from '../core/feedback/toast.service';
import { BrandMarkComponent } from '../core/branding/brand-mark.component';
import { valueOf } from '../shared/events';

/**
 * The page a signed-in account reaches when an administrator who set its password asked for a new one (plan 4.1,
 * 403 `password-change-required`): nothing else answers it until it changes the password. Then back to the app; or
 * sign out.
 */
@Component({
    selector: 'sfe-password-change-page',
    imports: [BrandMarkComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { class: 'account-page' },
    templateUrl: './password-change-page.component.html',
})
export class PasswordChangePageComponent {
    private readonly api = inject(Api);
    private readonly config = inject(ConfigService);
    private readonly router = inject(Router);
    private readonly toasts = inject(ToastService);

    protected readonly current = signal('');
    protected readonly password = signal('');
    protected readonly confirm = signal('');
    protected readonly busy = signal(false);
    protected readonly errors = signal<Record<string, string>>({});
    protected readonly error = signal<string | null>(null);
    protected readonly valueOf = valueOf;

    protected readonly mismatch = computed(() => this.confirm() !== '' && this.confirm() !== this.password());

    constructor() {
        inject(Title).setTitle($localize`New password – SFE`);
    }

    protected async change(event: Event): Promise<void> {
        event.preventDefault();
        if (!this.current() || !this.password() || this.mismatch()) return;
        this.busy.set(true);
        this.errors.set({});
        this.error.set(null);
        try {
            await this.api.changePassword(this.current(), this.password());
            this.toasts.success($localize`Password changed.`);
            this.config.clear();
            void this.router.navigateByUrl('/', { replaceUrl: true });
        } catch (error) {
            if (error instanceof ApiError && error.errors) {
                this.errors.set(Object.fromEntries(Object.entries(error.errors).map(([k, v]) => [k, v.join(' ')])));
            } else {
                this.error.set((error as Error).message);
            }
        } finally {
            this.busy.set(false);
        }
    }

    protected async signOut(): Promise<void> {
        try {
            await this.api.signOut();
        } finally {
            this.config.clear();
            void this.router.navigate(['/login'], { replaceUrl: true });
        }
    }
}
