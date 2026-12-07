import { ComponentFixture, TestBed } from '@angular/core/testing';
import {
    ALL_RIGHTS,
    ApiMock,
    buttonNamed,
    fakeConfig,
    loadConfig,
    mockApi,
    settle,
    testProviders,
} from '../../testing/fakes';
import { ApiError } from '../core/api/api.service';
import { ToastService } from '../core/feedback/toast.service';
import { WebhookDelivery, WebhookEvent, WebhookView } from '../core/models/webhook.models';
import { answerText, deliveryState, lastText, stateText } from './webhook-texts';
import { WebhooksComponent } from './webhooks.component';

const ALL_EVENTS: WebhookEvent[] = ['files.added', 'scan.ended', 'sync.ended', 'task.failed'];

function hook(overrides: Partial<WebhookView> = {}): WebhookView {
    return {
        id: 1,
        name: 'Home Assistant',
        url: 'https://example.com/api/webhook/sfe',
        events: ['files.added', 'task.failed'],
        enabled: true,
        created: '2026-12-07T09:00:00Z',
        createdBy: 'admin',
        turnedOffByFailures: null,
        lastAttempt: null,
        lastStatus: null,
        lastError: null,
        ...overrides,
    };
}

function delivery(overrides: Partial<WebhookDelivery> = {}): WebhookDelivery {
    return {
        id: 10,
        messageId: 'msg_1',
        event: 'webhook.test',
        state: 'delivered',
        created: '2026-12-07T10:00:00Z',
        attempts: 1,
        nextAttempt: null,
        lastAttempt: '2026-12-07T10:00:01Z',
        status: 204,
        durationMs: 120,
        error: null,
        ...overrides,
    };
}

describe('webhook texts', () => {
    it('says how a webhook stands and how its last message went', () => {
        expect(stateText(hook())).toBe('On');
        expect(stateText(hook({ enabled: false }))).toBe('Off');
        expect(stateText(hook({ enabled: false, turnedOffByFailures: '2026-12-07T10:00:00Z' }))).toBe(
            'Turned off after failures',
        );
        expect(lastText(hook())).toBeNull();
        expect(lastText(hook({ lastAttempt: '2026-12-07T10:00:00Z' }))).toContain('was delivered');
        expect(lastText(hook({ lastAttempt: '2026-12-07T10:00:00Z', lastError: 'Gone.' }))).toContain('failed. Gone.');
    });

    it('says where a message stands and its answer', () => {
        expect(deliveryState(delivery())).toBe('Delivered');
        expect(deliveryState(delivery({ state: 'waiting', nextAttempt: '2026-12-07T10:05:00Z' }))).toContain(
            'next attempt',
        );
        expect(answerText(delivery())).toBe('204, 120 ms');
        expect(answerText(delivery({ status: null, durationMs: 15000 }))).toBe('no answer, 15000 ms');
        expect(answerText(delivery({ attempts: 0 }))).toBe('');
    });
});

describe('WebhooksComponent', () => {
    let api: ApiMock;
    let fixture: ComponentFixture<WebhooksComponent>;
    const el = () => fixture.nativeElement as HTMLElement;
    const rows = () => [...el().querySelectorAll<HTMLElement>('.webhook-row')];

    async function create(hooks: WebhookView[] = [hook()], plainHttp = false): Promise<void> {
        api = mockApi();
        TestBed.configureTestingModule({ providers: testProviders(api) });
        api.webhooks.mockResolvedValue({ webhooks: hooks, events: ALL_EVENTS, plainHttp });
        await loadConfig(api, fakeConfig({ rights: ALL_RIGHTS }));
        fixture = TestBed.createComponent(WebhooksComponent);
        await settle();
    }

    afterEach(() => vi.restoreAllMocks());

    it('lists the webhooks with their address, events and state', async () => {
        await create([
            hook(),
            hook({
                id: 2,
                name: 'ntfy',
                enabled: false,
                turnedOffByFailures: '2026-12-07T10:00:00Z',
                lastAttempt: '2026-12-07T10:00:00Z',
                lastError: 'SFE couldn’t reach the receiver.',
            }),
        ]);

        const [first, second] = rows();
        expect(first.textContent).toContain('Home Assistant');
        expect(first.textContent).toContain('https://example.com/api/webhook/sfe');
        expect(first.textContent).toContain('Files added, Task failed');
        expect(first.textContent).toContain('On');
        expect(second.textContent).toContain('Turned off after failures');
        expect(second.querySelector('.webhook-last')!.textContent).toContain('couldn’t reach');
    });

    it('says when there is no webhook', async () => {
        await create([]);
        expect(el().textContent).toContain('No webhooks yet.');
    });

    it('makes a webhook and shows its secret once', async () => {
        await create([]);
        buttonNamed(el(), 'New webhook')!.click();
        await settle();
        const url = el().querySelector<HTMLInputElement>('#webhook-url')!;
        url.value = 'https://example.com/hook';
        url.dispatchEvent(new Event('input'));
        const scan = el().querySelector<HTMLInputElement>('[data-event="scan.ended"] input')!;
        scan.click();
        await settle();
        api.createWebhook.mockResolvedValue({ webhook: hook(), secret: 'whsec_abc' });
        api.webhooks.mockResolvedValue({ webhooks: [hook()], events: ALL_EVENTS, plainHttp: false });
        buttonNamed(el(), 'Save')!.click();
        await settle();

        expect(api.createWebhook).toHaveBeenCalledWith({
            name: null,
            url: 'https://example.com/hook',
            events: ['files.added', 'sync.ended', 'task.failed'],
            enabled: true,
        });
        expect(el().querySelector<HTMLInputElement>('#webhook-secret')!.value).toBe('whsec_abc');
        buttonNamed(el(), 'Done')!.click();
        await settle();
        expect(el().querySelector('#webhook-secret')).toBeNull();
    });

    it('shows the server’s reason when it refuses the address', async () => {
        await create([]);
        buttonNamed(el(), 'New webhook')!.click();
        await settle();
        const url = el().querySelector<HTMLInputElement>('#webhook-url')!;
        url.value = 'http://example.com/hook';
        url.dispatchEvent(new Event('input'));
        await settle();
        api.createWebhook.mockRejectedValue(new ApiError(400, 'The address must start with https://.'));
        buttonNamed(el(), 'Save')!.click();
        await settle();

        expect(el().querySelector('.webhook-form .form-error')!.textContent).toContain('must start with https://');
        expect(el().textContent).toContain('It must start with');
    });

    it('sends a test and shows the last messages', async () => {
        await create();
        api.testWebhook.mockResolvedValue({ deliveryId: 10 });
        api.webhookDeliveries.mockResolvedValue([delivery()]);
        const toast = vi.spyOn(TestBed.inject(ToastService), 'show');

        buttonNamed(rows()[0], 'Send test')!.click();
        await settle();

        expect(api.testWebhook).toHaveBeenCalledWith(1);
        expect(toast).toHaveBeenCalledWith(expect.stringContaining('Test message'));
        const line = rows()[0].querySelector('.webhook-delivery')!;
        expect(line.textContent).toContain('Test');
        expect(line.textContent).toContain('Delivered');
        expect(line.textContent).toContain('204, 120 ms');
    });

    it('makes a new secret and deletes, after asking', async () => {
        await create();
        vi.spyOn(window, 'confirm').mockReturnValue(true);
        api.renewWebhookSecret.mockResolvedValue({ secret: 'whsec_new' });
        api.deleteWebhook.mockResolvedValue(undefined);

        buttonNamed(rows()[0], 'Make a new secret')!.click();
        await settle();
        expect(el().querySelector<HTMLInputElement>('#webhook-secret')!.value).toBe('whsec_new');
        buttonNamed(rows()[0], 'Delete')!.click();
        await settle();
        expect(api.deleteWebhook).toHaveBeenCalledWith(1);
    });
});
