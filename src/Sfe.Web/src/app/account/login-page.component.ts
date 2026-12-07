import { ChangeDetectionStrategy, Component, computed, inject, OnInit, signal } from '@angular/core';
import { Title } from '@angular/platform-browser';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { Api, API_BASE, ApiError } from '../core/api/api.service';
import { ConfigService } from '../core/config.service';
import { ToastService } from '../core/feedback/toast.service';
import { SessionInfo } from '../core/models/access.models';
import { checkedOf, valueOf } from '../shared/events';
import { IconComponent } from '../shared/icon.component';
import { tellWeakPassword } from './weak-password';
import { PasswordResetComponent, PasswordResetDone } from './password-reset.component';
import { passkeySecondStepSession, passkeySession, passkeySignInError } from './passkeys/passkey-sign-in';
import { passkeysSupported } from './passkeys/webauthn';
import { BrandMarkComponent } from '../core/branding/brand-mark.component';
import { Branding } from '../core/branding/branding.service';

/**
 * The sign-in page (`login?return=`): a name and password, and the libraries open to visitors without an account.
 * Opened by the Api when a request needs a session; back to `return` once signed in. A server administrator locked
 * out (or without the password) recovers the account there: the server shows a one-time code where it runs, and the
 * code with a new password unlocks the account and signs it in. When the server mails reset codes, "Forgot your
 * password?" opens that reset instead (`sfe-password-reset`); the message's link (`reset#u=…&c=…`) opens it filled in.
 */
@Component({
    selector: 'sfe-login-page',
    imports: [IconComponent, RouterLink, PasswordResetComponent, BrandMarkComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: {
        class: 'account-page',
        '[class.with-background]': 'background()',
        '[style.background-image]': 'background()',
    },
    templateUrl: './login-page.component.html',
})
export class LoginPageComponent implements OnInit {
    private readonly api = inject(Api);
    private readonly config = inject(ConfigService);
    private readonly router = inject(Router);
    private readonly toasts = inject(ToastService);
    private readonly branding = inject(Branding);

    private readonly query = inject(ActivatedRoute).snapshot.queryParamMap;
    private readonly returnUrl = this.query.get('return');

    protected readonly session = signal<SessionInfo | null>(null);
    protected readonly userName = signal('');
    protected readonly password = signal('');
    protected readonly remember = signal(false);
    protected readonly busy = signal(false);
    protected readonly error = signal<string | null>(null);

    /** Recovering an administrator's account: with a code shown where the server runs, a new password. */
    protected readonly recovering = signal(false);
    /** How long the code works, once asked for; null before. */
    protected readonly codeMinutes = signal<number | null>(null);
    protected readonly code = signal('');
    /** Resetting the password with a code mailed (plan 3.3). */
    protected readonly resetting = signal(false);
    /** The reset opens on a code that an administrator handed over (plan 4.2). */
    protected readonly codeGiven = signal(false);
    /** The name and code of the message's link (`#u=…&c=…`), read once and taken out of the address. */
    protected readonly linkName = signal('');
    protected readonly linkCode = signal('');
    /** The ticket of a right password, while the second step's code is asked. */
    protected readonly secondStep = signal<string | null>(null);
    /** How the account answers its second step: a code of its app, one of its passkeys, or either. */
    protected readonly secondStepCode = signal(true);
    protected readonly secondStepPasskey = signal(false);
    /** Passkeys can be used on this page (a secure page, a browser that has them). */
    protected readonly passkeysHere = passkeysSupported();
    protected readonly confirm = signal('');
    protected readonly errors = signal<Record<string, string>>({});

    protected readonly resetTitle = $localize`Reset the password with a code that SFE mails to the account's address`;
    protected readonly recoverTitle = $localize`Recover a server administrator's account with a code the server shows \
where it runs`;
    protected readonly valueOf = valueOf;
    protected readonly checkedOf = checkedOf;

    /** The picture behind the page, when an administrator set one (its link is the server's, checked). */
    protected readonly background = computed(() => {
        const link = this.branding.background();
        return link ? `url("${link}")` : null;
    });
    protected readonly mismatch = computed(() => this.confirm() !== '' && this.confirm() !== this.password());
    /** The recovery's form is complete: a name, a code and the new password typed twice the same. */
    protected readonly canSetPassword = computed(
        () =>
            !this.busy() &&
            !!this.userName().trim() &&
            !!this.code().trim() &&
            !!this.password() &&
            this.password() === this.confirm(),
    );

    constructor() {
        inject(Title).setTitle($localize`Sign in – SFE`);
    }

    async ngOnInit(): Promise<void> {
        try {
            const session = await this.api.session();
            if (session.setupRequired) {
                void this.router.navigate(['/setup'], { replaceUrl: true });
                return;
            }
            if (session.user && session.canBrowse) {
                this.done();
                return;
            }
            this.session.set(session);
            this.error.set(singleSignOnError(this.query.get('sso')));
            this.readResetLink();
        } catch (error) {
            this.session.set({
                user: null,
                tenant: null,
                tenants: [],
                guestTenants: [],
                setupRequired: false,
                setupAvailable: false,
                canBrowse: false,
            });
            this.error.set($localize`Could not load the sign-in page: ${(error as Error).message}:reason:`);
        }
    }

    /** Leaves for the single sign-on provider; the server brings the browser back to `return` once signed in. */
    protected signInWithProvider(): void {
        const back = this.returnUrl && this.returnUrl.startsWith('/') ? this.returnUrl : '/';
        const query = new URLSearchParams({ return: back, remember: String(this.remember()) });
        location.assign(`${API_BASE}session/sso/start?${query}`);
    }

    protected async signIn(event: Event): Promise<void> {
        event.preventDefault();
        await this.signInWithForm();
    }

    /** A reset worked: signs in with the new password, the second step asked as at any sign-in. */
    protected async afterReset(reset: PasswordResetDone): Promise<void> {
        this.resetting.set(false);
        this.userName.set(reset.userName);
        this.password.set(reset.password);
        this.toasts.success($localize`Your password is changed. Your other sessions were signed out.`);
        await this.signInWithForm();
    }

    /** The second step's code, with the ticket the right password gave. */
    protected async completeSecondStep(event: Event): Promise<void> {
        event.preventDefault();
        const ticket = this.secondStep();
        if (!ticket || !this.code().trim()) return;
        this.busy.set(true);
        this.error.set(null);
        try {
            const session = await this.api.completeSecondStep(ticket, this.code().trim());
            this.done(session);
        } catch (error) {
            this.error.set((error as Error).message);
            this.code.set('');
            // An expired sign-in starts again from the password.
            if ((error as Error).message.includes('expired')) this.secondStep.set(null);
        } finally {
            this.busy.set(false);
        }
    }

    /** Signs in with a passkey, without a name or password. */
    protected async signInWithPasskey(): Promise<void> {
        await this.withPasskey(() => passkeySession(this.api, this.remember()));
    }

    /** Answers the second step with one of the account's passkeys. */
    protected async completeSecondStepWithPasskey(): Promise<void> {
        const ticket = this.secondStep();
        if (ticket) await this.withPasskey(() => passkeySecondStepSession(this.api, ticket));
    }

    protected leaveSecondStep(): void {
        this.secondStep.set(null);
        this.code.set('');
        this.error.set(null);
    }

    /** "Forgot your password?": the reset by e-mail when the server offers it, else the console recovery. */
    protected startRecovery(event: Event): void {
        event.preventDefault();
        if (this.session()?.passwordResetByMail) this.resetting.set(true);
        else this.recovering.set(true);
        this.password.set('');
        this.error.set(null);
    }

    /** From the reset by e-mail to the console recovery (no address on the account). */
    protected recoverOnConsole(): void {
        this.resetting.set(false);
        this.recovering.set(true);
        this.error.set(null);
    }

    /** A code from an administrator (plan 4.2): the reset form, open on the code. */
    protected useGivenCode(event: Event): void {
        event.preventDefault();
        this.recovering.set(false);
        this.codeGiven.set(true);
        this.resetting.set(true);
        this.error.set(null);
    }

    protected leaveReset(): void {
        this.resetting.set(false);
        this.codeGiven.set(false);
        this.linkName.set('');
        this.linkCode.set('');
    }

    protected leaveRecovery(): void {
        this.recovering.set(false);
        this.codeMinutes.set(null);
        this.code.set('');
        this.password.set('');
        this.confirm.set('');
        this.errors.set({});
        this.error.set(null);
    }

    protected async requestCode(): Promise<void> {
        this.busy.set(true);
        this.error.set(null);
        try {
            this.codeMinutes.set((await this.api.requestRecovery(this.userName().trim())).minutes);
        } catch (error) {
            this.error.set((error as Error).message);
        } finally {
            this.busy.set(false);
        }
    }

    protected async recover(event: Event): Promise<void> {
        event.preventDefault();
        if (!this.code().trim() || !this.password() || this.password() !== this.confirm()) return;
        this.busy.set(true);
        this.error.set(null);
        this.errors.set({});
        try {
            await this.api.completeRecovery(
                this.userName().trim(),
                this.code().trim(),
                this.password(),
                this.remember(),
            );
            this.done();
        } catch (error) {
            if (error instanceof ApiError && error.errors)
                this.errors.set(
                    Object.fromEntries(
                        Object.entries(error.errors).map(([key, messages]) => [key, messages.join(' ')]),
                    ),
                );
            else this.error.set((error as Error).message);
        } finally {
            this.busy.set(false);
        }
    }

    protected async browseAsGuest(tenant: string): Promise<void> {
        try {
            await this.api.browseAsGuest(tenant);
            this.done();
        } catch (error) {
            this.error.set((error as Error).message);
        }
    }

    private async signInWithForm(): Promise<void> {
        if (!this.userName().trim() || !this.password()) return;
        this.busy.set(true);
        this.error.set(null);
        try {
            const session = await this.api.signIn(this.userName().trim(), this.password(), this.remember());
            if (session.secondStep) {
                // The password was right: the second step's code finishes the sign-in (5.3b).
                this.secondStep.set(session.secondStep);
                this.secondStepPasskey.set(!!session.secondStepPasskey);
                this.secondStepCode.set(session.secondStepCode ?? !session.secondStepPasskey);
                this.password.set('');
                return;
            }
            if (!session.canBrowse) {
                this.error.set($localize`Your account isn't in any space yet: ask an administrator to add it to one.`);
                return;
            }
            this.done(session);
        } catch (error) {
            this.error.set((error as Error).message);
            this.password.set('');
        } finally {
            this.busy.set(false);
        }
    }

    /** A sign-in by passkey (`signIn`: the browser's ceremony and the server's answer). */
    private async withPasskey(signIn: () => Promise<SessionInfo>): Promise<void> {
        this.busy.set(true);
        this.error.set(null);
        try {
            const session = await signIn();
            if (!session.canBrowse) {
                this.error.set($localize`Your account isn't in any space yet: ask an administrator to add it to one.`);
                return;
            }
            this.done(session);
        } catch (error) {
            this.error.set(passkeySignInError(error));
            if ((error as Error).message.includes('expired: enter your name')) this.secondStep.set(null);
        } finally {
            this.busy.set(false);
        }
    }

    /** The message's link: `#u=name&c=code`, read then taken out of the address bar and the history. */
    private readResetLink(): void {
        const fragment = new URLSearchParams(location.hash.replace(/^#/, ''));
        const code = fragment.get('c');
        if (!code) return;
        this.linkName.set(fragment.get('u') ?? '');
        this.linkCode.set(code);
        this.resetting.set(true);
        history.replaceState(history.state, '', location.pathname + location.search);
    }

    /**
     * Signed in (or browsing as a guest): where the page was asked from, with the new session's configuration; first
     * the page changing the password when an administrator asked for a new one (nothing else would answer).
     */
    private done(session?: SessionInfo): void {
        this.config.clear();
        if (session?.passwordChangeRequired) {
            void this.router.navigate(['/password-change'], { replaceUrl: true });
            return;
        }
        if (session?.passwordWeak) tellWeakPassword(this.toasts, this.router);
        void this.router.navigateByUrl(this.returnUrl && this.returnUrl.startsWith('/') ? this.returnUrl : '/', {
            replaceUrl: true,
        });
    }
}

/** What the sign-in page says when the server sent it back from the single sign-on provider (`login?sso=`). */
export function singleSignOnError(code: string | null): string | null {
    switch (code) {
        case null:
            return null;
        case 'no-account':
            return $localize`Your account at the provider isn't linked to an account in SFE. Ask an administrator to \
create your account or to link it.`;
        case 'disabled':
            return $localize`This account is disabled. Ask an administrator.`;
        case 'expired':
            return $localize`The sign-in took too long, or it was started in another browser. Try again.`;
        case 'refused':
            return $localize`The provider didn't sign you in, or its answer couldn't be checked. Try again, or ask \
an administrator to look at the server's log.`;
        default:
            return $localize`Single sign-on isn't working right now. Sign in with your password, or ask an \
administrator to look at the server's log.`;
    }
}
