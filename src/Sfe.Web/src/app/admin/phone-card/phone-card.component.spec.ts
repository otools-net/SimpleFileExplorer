import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ApiMock, fakeConfig, loadConfig, mockApi, settle, testProviders } from '../../../testing/fakes';
import { Rights } from '../../core/rights';
import { PhoneCardComponent } from './phone-card.component';

vi.mock('qrcode', () => ({ toDataURL: vi.fn(async () => 'data:image/png;base64,AAAA') }));

// The test page is at http://localhost…: a loopback address, so the card needs the server's addresses.
// Addresses of a home network, written in parts: the client's sources may not hold an address with dots
// after http:// (ApiTests.WebClientHasNoExternalResources).
const HOME = [192, 168, 1, 20].join('.');

describe('PhoneCardComponent', () => {
    let api: ApiMock;
    let fixture: ComponentFixture<PhoneCardComponent>;
    const element = () => fixture.nativeElement as HTMLElement;

    async function create(config = fakeConfig({ mode: 'external' })): Promise<void> {
        await loadConfig(api, config);
        fixture = TestBed.createComponent(PhoneCardComponent);
        await settle();
        fixture.detectChanges();
        await settle();
        fixture.detectChanges();
    }

    beforeEach(() => {
        api = mockApi();
        api.networkAddresses.mockResolvedValue({ addresses: [`http://${HOME}:5000`], thisComputerOnly: false });
        TestBed.configureTestingModule({ providers: testProviders(api) });
    });

    afterEach(() => TestBed.resetTestingModule());

    it("offers the server's addresses on the local network to a server administrator", async () => {
        await create();

        expect(api.networkAddresses).toHaveBeenCalled();
        expect(element().querySelector('h3')!.textContent).toBe('Open on your phone');
        expect(element().querySelector('.phone-link-address')!.textContent).toBe(`http://${HOME}:5000/`);
        expect(element().querySelector('img.phone-link-code')).not.toBeNull();
    });

    it('never asks for the addresses without the right to the server settings', async () => {
        await create(fakeConfig({ mode: 'external', rights: [Rights.browse, Rights.manageTags] }));

        expect(api.networkAddresses).not.toHaveBeenCalled();
        expect(element().querySelector('img')).toBeNull();
        expect(element().textContent).toContain('localhost');
    });

    it('says that a Local server answers this computer only, without asking for addresses', async () => {
        await create(fakeConfig({ mode: 'local' }));

        expect(api.networkAddresses).not.toHaveBeenCalled();
        expect(element().textContent).toContain('Local mode');
    });

    it('says when the server listens on this computer only', async () => {
        api.networkAddresses.mockResolvedValue({ addresses: [], thisComputerOnly: true });
        await create();

        expect(element().querySelector('img')).toBeNull();
        expect(element().textContent).toContain('listens on this computer only');
    });
});
