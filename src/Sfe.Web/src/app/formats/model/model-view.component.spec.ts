import { TestBed } from '@angular/core/testing';
import { item } from '../../../testing/fakes';
import { FILE_SOURCE, FileSource } from '../file-source';
import { MODEL_DRAWING } from './model-drawing';
import { MAX_MODEL_BYTES, ModelProblem } from './model-resources';
import { ModelViewComponent } from './model-view.component';

const showModel = vi.fn();

const source: FileSource = {
    library: true,
    textFile: () => Promise.reject(new Error('not text')),
    original: (file) => `/raw/${file.path}`,
    download: (file) => `/raw/${file.path}?download=true`,
};

/** The files of the folder, by address; others answer 404. */
function serve(files: Record<string, string>): void {
    vi.spyOn(globalThis, 'fetch').mockImplementation((url) =>
        Promise.resolve(String(url) in files ? new Response(files[String(url)]) : new Response('', { status: 404 })),
    );
}

function create(path: string, size = 2048) {
    TestBed.configureTestingModule({
        providers: [
            { provide: FILE_SOURCE, useValue: source },
            { provide: MODEL_DRAWING, useValue: () => Promise.resolve(showModel) },
        ],
    });
    const fixture = TestBed.createComponent(ModelViewComponent);
    fixture.componentRef.setInput('item', item(path, { size }));
    fixture.detectChanges();
    return fixture;
}

async function shows(fixture: ReturnType<typeof create>, text: string): Promise<HTMLElement> {
    await vi.waitFor(() => {
        fixture.detectChanges();
        expect(fixture.nativeElement.textContent).toContain(text);
    });
    return fixture.nativeElement as HTMLElement;
}

describe('ModelViewComponent', () => {
    const scene = { triangles: 12, reset: vi.fn(), dispose: vi.fn() };

    beforeEach(() => {
        showModel.mockReset().mockResolvedValue(scene);
        scene.reset.mockReset();
        scene.dispose.mockReset();
    });

    afterEach(() => vi.restoreAllMocks());

    it('draws a model, says what it is, and resets the view', async () => {
        serve({ '/raw/Models/part.stl': 'solid' });
        const fixture = create('Models/part.stl');
        const host = await shows(fixture, '12 triangles');

        expect(host.textContent).toContain('STL');
        const [canvas, kind, data, files] = showModel.mock.calls[0];
        expect(canvas).toBeInstanceOf(HTMLCanvasElement);
        expect(kind).toBe('stl');
        expect(new TextDecoder().decode(data)).toBe('solid');
        expect(files.size).toBe(0);
        host.querySelector<HTMLButtonElement>('[data-reset]')!.click();
        expect(scene.reset).toHaveBeenCalled();

        fixture.destroy();
        expect(scene.dispose).toHaveBeenCalled();
    });

    it("loads a glTF model's files from its folder", async () => {
        const gltf = JSON.stringify({ buffers: [{ uri: 'boat.bin' }], images: [{ uri: 'sail%20cloth.png' }] });
        serve({ '/raw/Models/boat.gltf': gltf, '/raw/Models/boat.bin': 'bytes', '/raw/Models/sail cloth.png': 'png' });

        await shows(create('Models/boat.gltf'), 'glTF');

        const files: Map<string, Blob> = showModel.mock.calls[0][3];
        expect([...files.keys()]).toEqual(['boat.bin', 'sail%20cloth.png']);
        expect(await files.get('boat.bin')!.text()).toBe('bytes');
    });

    it('refuses a model naming a file outside its folder, without loading it', async () => {
        serve({ '/raw/Models/boat.gltf': JSON.stringify({ buffers: [{ uri: '../secret.bin' }] }) });

        await shows(create('Models/boat.gltf'), 'This model needs the file “../secret.bin”');

        expect(fetch).toHaveBeenCalledTimes(1);
        expect(showModel).not.toHaveBeenCalled();
    });

    it('says which file is missing', async () => {
        serve({ '/raw/Models/boat.gltf': JSON.stringify({ buffers: [{ uri: 'boat.bin' }] }) });

        await shows(create('Models/boat.gltf'), "SFE can't find it in the model's folder");
    });

    it('says so when the browser cannot draw in 3D, or the model cannot be read', async () => {
        serve({ '/raw/a.obj': 'v 0 0 0', '/raw/b.obj': 'nope' });
        showModel.mockRejectedValueOnce(new ModelProblem('webgl'));
        await shows(create('a.obj'), 'WebGL is turned off');

        TestBed.resetTestingModule();
        showModel.mockRejectedValueOnce(new Error('three.js failed'));
        await shows(create('b.obj'), 'SFE could not show this model');
    });

    it('leaves a model too large to read in the browser to be downloaded', async () => {
        serve({});

        await shows(create('big.glb', MAX_MODEL_BYTES + 1), 'This model is larger than 64 MB');

        expect(fetch).not.toHaveBeenCalled();
    });
});
