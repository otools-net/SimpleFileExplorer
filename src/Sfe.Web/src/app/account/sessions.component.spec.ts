import { TestBed } from '@angular/core/testing';
import { Api } from '../core/api/api.service';
import { SessionRow, SessionsComponent } from './sessions.component';

describe('SessionsComponent', () => {
    const row = (id: string, current = false): SessionRow => ({
        id,
        created: '2026-12-01T08:00:00Z',
        lastUsed: '2026-12-01T10:00:00Z',
        address: '198.51.100.7',
        browser: id === 'phone' ? 'Safari on iPhone' : null,
        current,
    });
    const api = {
        ownSessions: vi.fn(async () => [row('here', true), row('phone')]),
        accountSessions: vi.fn(async () => [row('theirs')]),
        endOwnSession: vi.fn(async () => undefined),
        endAccountSession: vi.fn(async () => undefined),
    };

    beforeEach(() => {
        Object.values(api).forEach((call) => call.mockClear());
        TestBed.configureTestingModule({ providers: [{ provide: Api, useValue: api }] });
    });

    afterEach(() => TestBed.resetTestingModule());

    async function create(account: number | null) {
        const fixture = TestBed.createComponent(SessionsComponent);
        fixture.componentRef.setInput('account', account);
        fixture.detectChanges();
        await fixture.whenStable();
        fixture.detectChanges();
        return { fixture, element: fixture.nativeElement as HTMLElement };
    }

    it("lists one's sessions, this browser without End, and ends another", async () => {
        const { fixture, element } = await create(null);

        expect(element.querySelectorAll('.session')).toHaveLength(2);
        expect(element.querySelector('.session-current')?.textContent).toContain('This browser');
        expect(element.textContent).toContain('Safari on iPhone');
        expect(element.textContent).toContain('An unknown browser');
        element.querySelector<HTMLButtonElement>('.session button')!.click();
        await fixture.whenStable();
        fixture.detectChanges();
        expect(api.endOwnSession).toHaveBeenCalledWith('phone');
        expect(element.querySelectorAll('.session')).toHaveLength(1);
    });

    it("shows another account's sessions to its administrator", async () => {
        const { fixture, element } = await create(7);

        element.querySelector<HTMLButtonElement>('.session button')!.click();
        await fixture.whenStable();
        expect(api.accountSessions).toHaveBeenCalledWith(7);
        expect(api.endAccountSession).toHaveBeenCalledWith(7, 'theirs');
    });
});
