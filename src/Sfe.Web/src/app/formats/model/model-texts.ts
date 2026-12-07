import { formatSize } from '../../core/format';
import { icu } from '../../core/i18n/icu';
import { ModelKind } from './model-files';
import { MAX_MODEL_BYTES, MAX_RESOURCE_BYTES, MAX_RESOURCES, ModelProblem } from './model-resources';

/** The model view's texts (agents/docs/features/model-viewer.md). Pure functions. */
export const modelTexts = {
    /** What the model is, at the bottom of the view. */
    kind: (kind: ModelKind) => ({ gltf: 'glTF', glb: 'glTF (GLB)', stl: 'STL', obj: 'OBJ' })[kind],
    triangles: (count: number) =>
        icu($localize`{count, plural, one {# triangle} other {{count, number} triangles}}`, { count }),
    /** Why the model isn't shown, and what to do. */
    problem: (problem: ModelProblem['kind'], uri = '') => {
        switch (problem) {
            case 'size':
                return $localize`This model is larger than ${formatSize(MAX_MODEL_BYTES)}:size:, so SFE doesn't \
show it here. Download it to open it in a 3D program.`;
            case 'outside':
                return $localize`This model needs the file “${uri}:name:”, which is outside the model's folder or on \
another site. SFE only loads the files that are in the same folder as the model, so it can't show this one.`;
            case 'missing':
                return $localize`This model needs the file “${uri}:name:”, but SFE can't find it in the model's \
folder, or you aren't allowed to open it.`;
            case 'large':
                return $localize`The files that this model needs are larger than \
${formatSize(MAX_RESOURCE_BYTES)}:size: together, so SFE doesn't show it here. Download the model to open it in a 3D \
program.`;
            case 'many':
                return $localize`This model needs more than ${MAX_RESOURCES}:count: other files, so SFE doesn't show \
it here. Download the model to open it in a 3D program.`;
            case 'webgl':
                return $localize`Your browser can't draw in 3D here, because WebGL is turned off or not available. \
Turn it on in the browser's settings, or download the model to open it in a 3D program.`;
            default:
                return $localize`SFE could not show this model. It may be damaged, or saved in a way that SFE \
doesn't read. Download it to open it in a 3D program.`;
        }
    },
};
