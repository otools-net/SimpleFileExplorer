import {
    ChangeDetectionStrategy,
    Component,
    computed,
    DestroyRef,
    effect,
    ElementRef,
    inject,
    input,
    signal,
    untracked,
    viewChild,
} from '@angular/core';
import { formatSize, joinParts } from '../../core/format';
import { LibraryItem } from '../../core/models/models';
import { IconComponent } from '../../shared/icon.component';
import { FILE_SOURCE } from '../file-source';
import { FileFormat } from '../formats';
import { MODEL_DRAWING, ModelScene } from './model-drawing';
import { ModelKind, modelKind } from './model-files';
import { gltfJson, externalUris, loadResources, MAX_MODEL_BYTES, ModelProblem, readAtMost } from './model-resources';
import { modelTexts } from './model-texts';

/**
 * A 3D model (agents/docs/features/model-viewer.md): glTF, GLB, STL or OBJ, drawn by three.js (in a chunk of its own),
 * turned with the mouse or fingers. A glTF model's other files are loaded only from its own folder (`model-resources`).
 * Read only.
 */
@Component({
    selector: 'sfe-model-view',
    imports: [IconComponent],
    changeDetection: ChangeDetectionStrategy.OnPush,
    host: {
        class: 'text-view model-view',
        // The wheel zooms and a finger turns the model: they don't step through the files.
        'data-owns-keys': '',
    },
    templateUrl: './model-view.component.html',
    styleUrl: './model-view.component.css',
})
export class ModelViewComponent {
    private readonly source = inject(FILE_SOURCE);
    private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
    private readonly drawing = inject(MODEL_DRAWING);

    readonly item = input.required<LibraryItem>();
    readonly format = input<FileFormat | null>(null);
    /** Opened ready to be changed: models are only shown. */
    readonly edit = input(false);
    private readonly canvas = viewChild.required<ElementRef<HTMLCanvasElement>>('canvas');

    protected readonly state = signal<'loading' | 'ready' | 'failed'>('loading');
    protected readonly message = signal('');
    private readonly triangles = signal(0);
    protected readonly details = computed(() => {
        const kind = modelKind(this.item());
        const size = this.item().size;
        return joinParts([
            kind ? modelTexts.kind(kind) : null,
            modelTexts.triangles(this.triangles()),
            size ? formatSize(size) : null,
        ]);
    });
    private scene: ModelScene | null = null;
    private requests: AbortController | null = null;

    constructor() {
        effect(() => {
            const item = this.item();
            untracked(() => void this.show(item));
        });
        inject(DestroyRef).onDestroy(() => {
            this.requests?.abort();
            this.close();
        });
    }

    protected reset(): void {
        this.scene?.reset();
    }

    private async show(item: LibraryItem): Promise<void> {
        this.requests?.abort();
        this.close();
        const requests = (this.requests = new AbortController());
        this.state.set('loading');
        try {
            const kind = modelKind(item);
            if (!kind) throw new ModelProblem('unreadable');
            const scene = await this.open(item, kind, requests.signal);
            if (requests.signal.aborted) {
                scene.dispose();
                return;
            }
            this.scene = scene;
            this.triangles.set(scene.triangles);
            this.state.set('ready');
        } catch (error) {
            if (requests.signal.aborted) return;
            const problem = error instanceof ModelProblem ? error : null;
            this.message.set(modelTexts.problem(problem?.kind ?? 'unreadable', problem?.uri));
            this.state.set('failed');
        }
    }

    /** Reads the model and the files it names, then draws it. */
    private async open(item: LibraryItem, kind: ModelKind, signal: AbortSignal): Promise<ModelScene> {
        if ((item.size ?? 0) > MAX_MODEL_BYTES) throw new ModelProblem('size');
        const [response, draw] = await Promise.all([
            fetch(this.source.original(item), { signal, credentials: 'same-origin' }),
            this.drawing(),
        ]);
        if (!response.ok) throw new ModelProblem('unreadable');
        const blob = await readAtMost(response, MAX_MODEL_BYTES);
        if (!blob) throw new ModelProblem('size');
        const data = await blob.arrayBuffer();
        const uris = kind === 'gltf' || kind === 'glb' ? externalUris(gltfJson(data, kind === 'glb')) : [];
        const files = await loadResources(item.path, uris, (path) => this.address(item, path), signal);
        const background = getComputedStyle(this.host.nativeElement).getPropertyValue('--reader-bg').trim();
        return draw(this.canvas().nativeElement, kind, data, files, background);
    }

    /** The address of the file at `path`, next to the model, read as the model is. */
    private address(item: LibraryItem, path: string): string {
        return this.source.original({ ...item, path, name: path.slice(path.lastIndexOf('/') + 1) });
    }

    private close(): void {
        this.scene?.dispose();
        this.scene = null;
    }
}
