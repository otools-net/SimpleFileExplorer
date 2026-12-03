import { ChangeDetectionStrategy, Component, computed, inject, input, OnInit, output, signal } from '@angular/core';
import { Api, ApiError } from '../core/api/api.service';
import { valueOf } from '../shared/events';

/** The name and the new password of a reset that worked: the sign-in page signs in with them. */
export interface PasswordResetDone {
    userName: string;
    password: string;
}

/**
 * The sign-in page's reset of a forgotten password by e-mail (plan 3.3): the account's name asks for a code (the
 * answer is the same for every name), then the code and a new password set it. Opened from the link of the message,
 * the name and code are already there. A reset doesn't sign in: `done` gives the name and password to sign in with,
 * so that the second step is asked as at any sign-in.
 */
@Component({
    selector: 'sfe-password-reset',
    changeDetection: ChangeDetectionStrategy.OnPush,
    templateUrl: './password-reset.component.html',
})
export class PasswordResetComponent implements OnInit {
    private readonly api = inject(Api);

    /** The name typed on the sign-in page, or the link's. */
    readonly initialName = input('');
    /** The link's code: the form opens on the new password. */
    readonly initialCode = input('');
    /** Opens on the code: one that an administrator handed over. */
    readonly codeGiven = input(false);
    readonly done = output<PasswordResetDone>();
    readonly back = output();
    /** The console recovery of a server administrator instead. */
    readonly consoleRecovery = output();

    protected readonly userName = signal('');
    protected readonly code = signal('');
    protected readonly password = signal('');
    protected readonly confirm = signal('');
    /** How long the code works, once asked for; null before (or opened from the link). */
    protected readonly minutes = signal<number | null>(null);
    /** The form that takes the code is shown. */
    protected readonly codeAsked = signal(false);
    protected readonly busy = signal(false);
    protected readonly error = signal<string | null>(null);
    protected readonly errors = signal<Record<string, string>>({});
    protected readonly otherWaysTitle = $localize`Ask an administrator, or recover a server administrator's account \
with a code the server shows where it runs`;
    protected readonly valueOf = valueOf;

    protected readonly mismatch = computed(() => this.confirm() !== '' && this.confirm() !== this.password());
    /** Every field is filled in, the password typed twice the same. */
    protected readonly complete = computed(
        () =>
            !!this.userName().trim() && !!this.code().trim() && !!this.password() && this.password() === this.confirm(),
    );

    ngOnInit(): void {
        this.userName.set(this.initialName());
        this.code.set(this.initialCode());
        this.codeAsked.set(this.initialCode() !== '' || this.codeGiven());
    }

    protected async requestCode(event: Event): Promise<void> {
        event.preventDefault();
        if (!this.userName().trim()) return;
        await this.run(async () => {
            this.minutes.set((await this.api.requestPasswordReset(this.userName().trim())).minutes);
            this.codeAsked.set(true);
        });
    }

    protected async reset(event: Event): Promise<void> {
        event.preventDefault();
        if (!this.userName().trim() || !this.code().trim() || !this.password() || this.mismatch()) return;
        await this.run(async () => {
            await this.api.completePasswordReset(this.userName().trim(), this.code().trim(), this.password());
            this.done.emit({ userName: this.userName().trim(), password: this.password() });
        });
    }

    /** Back to asking for a code (another name, or a new code). */
    protected askAgain(): void {
        this.codeAsked.set(false);
        this.minutes.set(null);
        this.code.set('');
        this.errors.set({});
        this.error.set(null);
    }

    /** A code that an administrator handed over: straight to the form that takes it. */
    protected haveCode(event: Event): void {
        event.preventDefault();
        this.codeAsked.set(true);
        this.error.set(null);
    }

    protected openConsole(event: Event): void {
        event.preventDefault();
        this.consoleRecovery.emit();
    }

    /** Runs a call, its field errors under the fields, others above the button. */
    private async run(call: () => Promise<void>): Promise<void> {
        this.busy.set(true);
        this.error.set(null);
        this.errors.set({});
        try {
            await call();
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
}
