import { NgComponentOutlet } from '@angular/common';
import {
    afterNextRender,
    ChangeDetectionStrategy,
    Component,
    computed,
    ElementRef,
    inject,
    Injector,
    input,
    OnInit,
    output,
    runInInjectionContext,
    signal,
    viewChild,
} from '@angular/core';
import { RouterLink } from '@angular/router';
import { helpLink } from '../help/help-files';
import { HelpComponent } from '../shared/help.component';
import { IconComponent } from '../shared/icon.component';
import { WIZARD_CONTEXT, WizardContext } from './wizard-context';
import { WizardDefinition, WizardEnd, WizardRedirect, WizardResume, WizardStep } from './wizard-definition';
import { keepDraft, takeDraft } from './wizard-kept';
import { requestFieldErrors, requestProblem } from './wizard-run';

/** Where the wizard stands: one of its steps, the review before Finish, or the end once saved. */
export type WizardStage = { kind: 'step'; id: string } | { kind: 'review' } | { kind: 'end' };

type Step = WizardStep<unknown>;

/**
 * Runs a wizard (wizard-definition.ts): its steps one after the other ("Step n of m", the steps left out by earlier
 * answers not counted), Back keeping what was typed, each step's check on Next, the review, the one save on Finish and
 * the end. A refusal is shown by its field on the step that asks for it. The draft lives here only: a reload starts
 * again (the page's guard says so). Only a Finish that sends the browser to another site keeps it in the tab until it
 * comes back (`WizardResume`, wizard-kept.ts).
 */
@Component({
    selector: 'sfe-wizard',
    imports: [NgComponentOutlet, RouterLink, HelpComponent, IconComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: { class: 'wizard', '(window:beforeunload)': 'onBeforeUnload($event)' },
    templateUrl: './wizard.component.html',
})
export class WizardComponent implements OnInit {
    private readonly injector = inject(Injector);

    readonly definition = input.required<WizardDefinition<unknown>>();
    /** The page's query besides `id`: what another site sent back after a Finish's redirect (`made=7`). */
    readonly returned = input<Record<string, string>>({});
    /** Cancel, or Done at the end: the page goes back to where the wizard belongs. */
    readonly closed = output<void>();
    private readonly title = viewChild<ElementRef<HTMLElement>>('stageTitle');

    readonly draft = signal<unknown>(null);
    readonly stage = signal<WizardStage>({ kind: 'review' });
    readonly busy = signal(false);
    readonly error = signal<string | null>(null);
    readonly errors = signal<Record<string, string>>({});
    readonly ended = signal<WizardEnd | null>(null);
    /** The draft as it started, to tell whether anything was typed. */
    private initial = '';
    /** Off to another site with the draft kept: leaving is no loss. */
    private readonly away = signal(false);

    /** What the steps' components get. */
    private readonly context: WizardContext<unknown> = {
        draft: this.draft,
        errors: this.errors.asReadonly(),
        busy: this.busy.asReadonly(),
        change: (changes) => this.draft.update((draft) => ({ ...(draft as object), ...changes })),
    };
    protected readonly stepInjector = Injector.create({
        providers: [{ provide: WIZARD_CONTEXT, useValue: this.context }],
        parent: this.injector,
    });

    /** The steps not left out by the answers so far. */
    protected readonly steps = computed(() => this.definition().steps.filter((step) => !step.skip?.(this.draft())));
    readonly current = computed(() => {
        const stage = this.stage();
        return stage.kind === 'step' ? (this.steps().find((step) => step.id === stage.id) ?? null) : null;
    });
    /** "Step n of m": the review counts as the last one. */
    protected readonly number = computed(() => {
        const stage = this.stage();
        if (stage.kind === 'end') return null;
        const index = stage.kind === 'review' ? this.steps().length : this.stepIndex();
        return { at: index + 1, of: this.steps().length + 1 };
    });
    /** Back is offered from the second step on. */
    protected readonly canGoBack = computed(() => (this.number()?.at ?? 0) > 1);
    protected readonly canGoOn = computed(() => {
        const step = this.current();
        return !this.busy() && (step ? step.valid(this.draft()) : this.stage().kind === 'review');
    });
    /** Something was typed and not saved yet. */
    readonly dirty = computed(() => !this.ended() && !this.away() && JSON.stringify(this.draft()) !== this.initial);
    protected readonly review = computed(() =>
        this.steps().map((step) => ({ step, lines: step.review(this.draft()) })),
    );

    ngOnInit(): void {
        const kept = takeDraft(this.definition().id);
        const resume = this.definition().resume;
        if (kept !== null && resume && Object.keys(this.returned()).length) void this.resume(kept, resume);
        else this.start();
    }

    protected readonly helpHref = (step: Step) => helpLink(this.definition().helpPage, step.helpAnchor);

    /** A new draft, at the first step (also "Run again" at the end). */
    start(): void {
        const draft = this.definition().initialDraft();
        this.draft.set(draft);
        this.initial = JSON.stringify(draft);
        this.ended.set(null);
        this.go({ kind: 'step', id: this.steps()[0].id });
    }

    /** Next (Enter in a field too): the step's check first; Finish on the review. */
    async next(event?: Event): Promise<void> {
        event?.preventDefault();
        if (!this.canGoOn()) return;
        if (this.stage().kind === 'review') return this.finish();
        const step = this.current();
        if (!step) return;
        if (!(await this.check(step))) return;
        const following = this.steps()[this.steps().indexOf(step) + 1];
        this.go(following ? { kind: 'step', id: following.id } : { kind: 'review' });
    }

    back(): void {
        const steps = this.steps();
        if (this.stage().kind === 'review') this.go({ kind: 'step', id: steps[steps.length - 1].id });
        else {
            const index = this.stepIndex();
            if (index > 0) this.go({ kind: 'step', id: steps[index - 1].id });
        }
    }

    /** Goes to a step from the review ("Change"). */
    open(step: Step): void {
        this.go({ kind: 'step', id: step.id });
    }

    /** May the page be left: nothing typed, or the person agrees to lose it. */
    canLeave(): boolean {
        return !this.dirty() || confirm($localize`Leave the wizard? What you have chosen so far is lost.`);
    }

    protected onBeforeUnload(event: BeforeUnloadEvent): void {
        if (this.dirty()) event.preventDefault();
    }

    /** The index of the step shown among `steps`; -1 on the review or the end. */
    private stepIndex(): number {
        const stage = this.stage();
        return stage.kind === 'step' ? this.steps().findIndex((step) => step.id === stage.id) : -1;
    }

    /** The step's check: refusals of its fields (or earlier steps') keep it; those of later steps wait for them. */
    private async check(step: Step): Promise<boolean> {
        const check = step.check;
        if (!check) return true;
        const steps = this.steps();
        const fields = new Set(steps.slice(0, steps.indexOf(step) + 1).flatMap((s) => s.fields));
        try {
            await this.request(() => check(this.draft()));
            return true;
        } catch (error) {
            const refused = requestFieldErrors(error);
            if (!refused) this.error.set(requestProblem(error));
            else {
                const own = Object.entries(refused).filter(([field]) => asks([...fields], field));
                if (!own.length) return true;
                this.showOn(refused);
            }
            return false;
        }
    }

    /** The browser leaves for `address` (another site, which sends it back to the wizard). */
    private leaveFor(address: string): void {
        window.location.assign(address);
    }

    /** The one save: the end, off to another site, or back to the step whose field was refused. */
    private async finish(): Promise<void> {
        try {
            const end = await this.request(() => this.definition().finish(this.draft()));
            if ('redirect' in end) return this.redirect(end);
            this.ended.set(end);
            this.go({ kind: 'end' });
        } catch (error) {
            this.refused(error);
        }
    }

    /** Keeps the draft in the tab (without what `keep` leaves out) and leaves. */
    private redirect(away: WizardRedirect): void {
        const definition = this.definition();
        keepDraft(definition.id, definition.resume?.keep?.(this.draft()) ?? this.draft());
        this.away.set(true);
        this.leaveFor(away.redirect);
    }

    /** Back from another site: the kept draft at the review, then the end (or the refusal above Finish). */
    private async resume(kept: unknown, resume: WizardResume<unknown>): Promise<void> {
        this.initial = JSON.stringify(this.definition().initialDraft());
        this.draft.set(kept);
        this.go({ kind: 'review' });
        try {
            const end = await this.request(() => resume.run(kept, this.returned()));
            this.ended.set(end);
            this.go({ kind: 'end' });
        } catch (error) {
            this.refused(error);
        }
    }

    /** The save's refusal: on the step of its field, or above the buttons. */
    private refused(error: unknown): void {
        const fields = requestFieldErrors(error);
        if (fields) this.showOn(fields);
        else this.error.set(requestProblem(error));
    }

    /** Runs a check or the save in an injection context, busy meanwhile. */
    private async request<T>(action: () => Promise<T>): Promise<T> {
        this.busy.set(true);
        this.error.set(null);
        this.errors.set({});
        try {
            return await runInInjectionContext(this.injector, action);
        } finally {
            this.busy.set(false);
        }
    }

    /** Refusals shown on the first step asking for one of their fields; those of no step above the buttons. */
    private showOn(refused: Record<string, string>): void {
        const step = this.steps().find((s) => Object.keys(refused).some((field) => asks(s.fields, field)));
        if (!step) {
            this.error.set(Object.values(refused).join(' '));
            return;
        }
        if (this.current() !== step) this.go({ kind: 'step', id: step.id });
        this.errors.set(refused);
    }

    private go(stage: WizardStage): void {
        this.stage.set(stage);
        this.error.set(null);
        this.errors.set({});
        // The new step's title takes the focus, so that screen readers say where the person is.
        afterNextRender(() => this.title()?.nativeElement.focus(), { injector: this.injector });
    }
}

/** One of `names` is `field`, or a prefix ending with a dot naming it (`app.` names `app.appKey`). */
function asks(names: readonly string[], field: string): boolean {
    return names.some((name) => name === field || (name.endsWith('.') && field.startsWith(name)));
}
