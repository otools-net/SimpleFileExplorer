import { TestBed } from '@angular/core/testing';
import { Api } from '../core/api/api.service';
import { SecondStepComponent, SecondStepStatus } from './second-step.component';

vi.mock('qrcode', () => ({ toDataURL: vi.fn(async () => 'data:image/png;base64,AAAA') }));

describe('SecondStepComponent', () => {
    let status: SecondStepStatus;
    const api = {
        secondStepStatus: vi.fn(async () => status),
        beginSecondStep: vi.fn(async () => ({
            secret: 'JBSWY3DPEHPK3PXP',
            address: 'otpauth://totp/SFE:sam?secret=X',
        })),
        confirmSecondStep: vi.fn(async () => {
            status = { on: true, recoveryCodes: null, recoveryCodesLeft: 10 } as unknown as SecondStepStatus;
            return { recoveryCodes: ['abcde-fghjk', 'mnpqr-stuvw'] };
        }),
        turnOffSecondStep: vi.fn(async () => {
            status = { on: false, recoveryCodesLeft: null };
        }),
    };

    beforeEach(() => {
        status = { on: false, recoveryCodesLeft: null };
        Object.values(api).forEach((call) => call.mockClear());
        TestBed.configureTestingModule({ providers: [{ provide: Api, useValue: api }] });
    });

    afterEach(() => TestBed.resetTestingModule());

    async function settle(fixture: { whenStable(): Promise<unknown>; detectChanges(): void }) {
        await fixture.whenStable();
        fixture.detectChanges();
        await fixture.whenStable();
        fixture.detectChanges();
    }

    function button(element: HTMLElement, text: string): HTMLButtonElement {
        return [...element.querySelectorAll('button')].find((each) => each.textContent?.includes(text))!;
    }

    it('turns on with a code, shows the recovery codes once, then says it is on', async () => {
        const fixture = TestBed.createComponent(SecondStepComponent);
        const element = fixture.nativeElement as HTMLElement;
        fixture.detectChanges();
        await settle(fixture);

        button(element, 'Turn on').click();
        await settle(fixture);
        expect(element.querySelector('.second-step-secret code')?.textContent).toBe('JBSWY3DPEHPK3PXP');
        expect(element.querySelector<HTMLImageElement>('.second-step-qr')?.src).toContain('data:image/png');

        const code = element.querySelector<HTMLInputElement>('#second-step-code')!;
        code.value = '123456';
        code.dispatchEvent(new Event('input'));
        fixture.detectChanges();
        element.querySelector('form')!.dispatchEvent(new Event('submit'));
        await settle(fixture);
        expect(api.confirmSecondStep).toHaveBeenCalledWith('123456');
        expect([...element.querySelectorAll('.recovery-codes code')].map((each) => each.textContent)).toEqual([
            'abcde-fghjk',
            'mnpqr-stuvw',
        ]);

        button(element, 'I kept them').click();
        await settle(fixture);
        expect(element.textContent).toContain('10 recovery codes left');
    });

    it('turns off with the password and a code', async () => {
        status = { on: true, recoveryCodesLeft: 9 };
        const fixture = TestBed.createComponent(SecondStepComponent);
        const element = fixture.nativeElement as HTMLElement;
        fixture.detectChanges();
        await settle(fixture);

        button(element, 'Turn off').click();
        await settle(fixture);
        for (const [id, value] of [
            ['#second-step-password', 'sam-password'],
            ['#second-step-off-code', 'abcde-fghjk'],
        ]) {
            const input = element.querySelector<HTMLInputElement>(id)!;
            input.value = value;
            input.dispatchEvent(new Event('input'));
        }
        fixture.detectChanges();
        element.querySelector('form')!.dispatchEvent(new Event('submit'));
        await settle(fixture);

        expect(api.turnOffSecondStep).toHaveBeenCalledWith('sam-password', 'abcde-fghjk');
        expect(button(element, 'Turn on')).toBeTruthy();
    });
});
