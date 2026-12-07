import {
    Box3,
    BufferGeometry,
    Color,
    DirectionalLight,
    HemisphereLight,
    LoadingManager,
    Material,
    Mesh,
    MeshStandardMaterial,
    Object3D,
    PerspectiveCamera,
    PMREMGenerator,
    Scene,
    Texture,
    TextureLoader,
    Vector3,
    WebGLRenderer,
} from 'three';
import { OrbitControls } from 'three/examples/jsm/controls/OrbitControls.js';
import { RoomEnvironment } from 'three/examples/jsm/environments/RoomEnvironment.js';
import { GLTFLoader, GLTFParser } from 'three/examples/jsm/loaders/GLTFLoader.js';
import { OBJLoader } from 'three/examples/jsm/loaders/OBJLoader.js';
import { STLLoader } from 'three/examples/jsm/loaders/STLLoader.js';
import type { ModelScene } from './model-drawing';
import type { ModelKind } from './model-files';
import { dataUriBytes, ModelProblem } from './model-resources';

/*
 * The 3D scene of the model view (agents/docs/features/model-viewer.md), drawn by three.js (MIT) in the view's chunk:
 * the model lit by a neutral room, framed at the start, turned, moved and zoomed with the mouse or fingers
 * (OrbitControls), drawn only when something moved.
 */

/** What a picture the model names that SFE didn't load itself becomes: nothing (it fails to load). */
const BLOCKED = 'data:,';

/** The grey of a model without colours of its own (STL). */
const PLAIN = 0xb4bcc8;

/**
 * Shows the model `data` of `kind` on `canvas`. A glTF model's other files are read only from `files` (by their names
 * in the model, loaded by `model-resources.ts`) or from the model itself; any other address fails. Throws when the
 * browser can't draw (no WebGL) or the model can't be read.
 */
export async function showModel(
    canvas: HTMLCanvasElement,
    kind: ModelKind,
    data: ArrayBuffer,
    files: ReadonlyMap<string, Blob>,
    background: string,
): Promise<ModelScene> {
    const model = await readModel(kind, data, files);
    const renderer = createRenderer(canvas);
    renderer.setPixelRatio(Math.min(globalThis.devicePixelRatio || 1, 2));
    const scene = new Scene();
    scene.background = new Color(background || '#171a21');
    const environment = new PMREMGenerator(renderer).fromScene(new RoomEnvironment(), 0.04).texture;
    scene.environment = environment;
    scene.add(new HemisphereLight(0xffffff, 0x444444, 1));
    const camera = new PerspectiveCamera(45, 1, 0.01, 1000);
    const light = new DirectionalLight(0xffffff, 1.5);
    light.position.set(1, 2, 3);
    camera.add(light);
    scene.add(camera, model);

    const controls = new OrbitControls(camera, canvas);
    controls.enableDamping = true;
    frame(model, camera, controls);
    const draw = () => renderer.render(scene, camera);
    const resize = () => {
        const { clientWidth: width, clientHeight: height } = canvas;
        if (!width || !height) return;
        renderer.setSize(width, height, false);
        camera.aspect = width / height;
        camera.updateProjectionMatrix();
        draw();
    };
    const observer = new ResizeObserver(resize);
    observer.observe(canvas);
    resize();
    // Drawn again only while the view moves (turned, or slowing down after it).
    renderer.setAnimationLoop(() => {
        if (controls.update()) draw();
    });
    return {
        triangles: countTriangles(model),
        reset: () => {
            controls.reset();
            draw();
        },
        dispose: () => {
            observer.disconnect();
            renderer.setAnimationLoop(null);
            controls.dispose();
            disposeObject(model);
            environment.dispose();
            renderer.dispose();
            renderer.forceContextLoss();
        },
    };
}

/** The drawing of the canvas; a `ModelProblem` ('webgl') when the browser can't draw in 3D. */
function createRenderer(canvas: HTMLCanvasElement): WebGLRenderer {
    try {
        return new WebGLRenderer({ canvas, antialias: true });
    } catch {
        throw new ModelProblem('webgl');
    }
}

/** The model as three.js objects; its colours and textures as the file gives them. */
async function readModel(kind: ModelKind, data: ArrayBuffer, files: ReadonlyMap<string, Blob>): Promise<Object3D> {
    try {
        if (kind === 'stl') {
            const geometry = new STLLoader().parse(data);
            return new Mesh(geometry, plainMaterial(Boolean(geometry.getAttribute('color'))));
        }
        if (kind === 'obj') {
            // Its materials are in a file of their own (.mtl), not read: plain, as STL.
            const model = new OBJLoader().parse(new TextDecoder().decode(data));
            model.traverse((object) => {
                const mesh = object as Mesh;
                if (!mesh.isMesh) return;
                (Array.isArray(mesh.material) ? mesh.material : [mesh.material]).forEach((m) => m.dispose());
                mesh.material = plainMaterial(Boolean(mesh.geometry.getAttribute('color')));
            });
            return model;
        }
        return await readGltf(data, files);
    } catch (error) {
        throw error instanceof ModelProblem ? error : new ModelProblem('unreadable');
    }
}

/** The material of a model without its own: grey, or the colours of its points (`colours`). */
function plainMaterial(colours = false): MeshStandardMaterial {
    return new MeshStandardMaterial({ color: colours ? 0xffffff : PLAIN, vertexColors: colours, roughness: 0.6 });
}

/**
 * A glTF model, its buffers and pictures taken from `files` or from itself, never fetched: the page's policy lets
 * scripts fetch nothing but the server (no `blob:` or `data:`), so three.js's own loaders are replaced by ones that
 * read the bytes SFE holds, and pictures load as `<img>` from `blob:` addresses SFE makes (which the policy allows).
 * These loaders are fields of three.js's GLTFParser (0.187.0, pinned): see model-viewer.md before updating three.
 */
async function readGltf(data: ArrayBuffer, files: ReadonlyMap<string, Blob>): Promise<Object3D> {
    const addresses = new Map<string, string>();
    const manager = new LoadingManager();
    manager.setURLModifier((url) => {
        if (/^(data|blob):/i.test(url)) return url;
        const file = files.get(url);
        if (!file) return BLOCKED;
        const address = addresses.get(url) ?? URL.createObjectURL(file);
        addresses.set(url, address);
        return address;
    });
    const loader = new GLTFLoader(manager);
    loader.register((parser: GLTFParser) => {
        const fields = parser as unknown as { fileLoader: unknown; textureLoader: unknown };
        fields.fileLoader = {
            load: (url: string, onLoad: (bytes: ArrayBuffer) => void, _: unknown, onError: (e: unknown) => void) =>
                void bufferOf(url, files).then(onLoad, onError),
        };
        fields.textureLoader = new TextureLoader(manager);
        return { name: 'SFE_files_held' };
    });
    try {
        return (await loader.parseAsync(data, '')).scene;
    } finally {
        addresses.forEach((address) => URL.revokeObjectURL(address));
    }
}

/** A buffer of a glTF model: in the model (`data:`) or among the files SFE loaded. */
async function bufferOf(url: string, files: ReadonlyMap<string, Blob>): Promise<ArrayBuffer> {
    const held = dataUriBytes(url) ?? (await files.get(url)?.arrayBuffer());
    if (!held) throw new ModelProblem('unreadable');
    return held;
}

/** Places the camera to see the whole model, turned a little, and keeps that as the view to go back to. */
function frame(model: Object3D, camera: PerspectiveCamera, controls: OrbitControls): void {
    const box = new Box3().setFromObject(model);
    if (box.isEmpty()) throw new ModelProblem('unreadable');
    const center = box.getCenter(new Vector3());
    const radius = Math.max(box.getSize(new Vector3()).length() / 2, 1e-6);
    const distance = radius / Math.sin((camera.fov * Math.PI) / 360);
    camera.near = distance / 1000;
    camera.far = distance * 100;
    camera.position.copy(center).add(new Vector3(0.6, 0.45, 1).normalize().multiplyScalar(distance * 1.1));
    camera.updateProjectionMatrix();
    controls.target.copy(center);
    controls.minDistance = radius / 100;
    controls.maxDistance = distance * 20;
    controls.update();
    controls.saveState();
}

function countTriangles(model: Object3D): number {
    let triangles = 0;
    model.traverse((object) => {
        const geometry = (object as Mesh).geometry as BufferGeometry | undefined;
        if (!geometry) return;
        const count = geometry.index?.count ?? geometry.getAttribute('position')?.count ?? 0;
        triangles += (object as Mesh).isMesh ? Math.floor(count / 3) : count;
    });
    return triangles;
}

function disposeObject(model: Object3D): void {
    model.traverse((object) => {
        const mesh = object as Mesh;
        mesh.geometry?.dispose();
        const materials = Array.isArray(mesh.material) ? mesh.material : mesh.material ? [mesh.material] : [];
        for (const material of materials as Material[]) {
            for (const value of Object.values(material)) if (value instanceof Texture) value.dispose();
            material.dispose();
        }
    });
}
