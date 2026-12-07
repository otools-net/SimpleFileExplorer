import { AUDIO_KEYS, PLAYER_KEYS } from '../../player/player-key-bindings';
import { EDITOR_KEYS } from '../../editor/editor-key-bindings';
import { TEXT_KEYS } from '../../formats/text/text-key-bindings';
import { LISTING_KEYS } from '../../library/listing-key-bindings';
import { TIMELINE_KEYS } from '../../library/timeline/timeline-key-bindings';
import { TREE_KEYS } from '../../library/folder-tree/folder-tree-key-bindings';
import { SLIDESHOW_KEYS } from '../../library/viewer/slideshow/slideshow-key-bindings';
import { VIEWER_KEYS } from '../../library/viewer/viewer-key-bindings';
import { GLOBAL_KEYS } from '../global-keys';
import { MINI_PLAYER_KEYS } from '../../player/mini/mini-player-key-bindings';
import { KeyRegistry } from '../key-binding';
import { SheetArea } from './sheet-areas';

/** What a key does, for each binding of a registry (a missing one is a build error). */
type Labels<T extends KeyRegistry> = Readonly<Record<keyof T, string>>;

/** The title of each area's group in the sheet. */
export const AREA_TITLES: Readonly<Record<SheetArea, string>> = {
    listing: $localize`:keys of the list of files:Folder and search results`,
    timeline: $localize`:keys of the timeline view:Timeline`,
    tree: $localize`:keys of the folder tree:Folder tree`,
    viewer: $localize`Viewer`,
    slideshow: $localize`Slideshow`,
    video: $localize`Video player`,
    audio: $localize`Audio player`,
    text: $localize`Text file`,
    editor: $localize`Picture editor`,
    mini: $localize`Music player`,
    global: $localize`:keys that work on every page:Everywhere`,
};

const LISTING_LABELS: Labels<typeof LISTING_KEYS> = {
    move: $localize`Move to the item beside, above or below (once an item has the focus)`,
    ends: $localize`Move to the first or the last item loaded`,
    extend: $localize`Move and select the items passed`,
    select: $localize`Select the item, or deselect it`,
    open: $localize`Open the item`,
    selectAll: $localize`Select every item`,
    cut: $localize`Cut the selection, to move it with a paste`,
    copy: $localize`Copy the selection, to copy it with a paste`,
    paste: $localize`Paste into this folder`,
    newFolder: $localize`Make a new folder`,
    delete: $localize`Move the selection to the trash`,
    deleteForGood: $localize`Delete the selection for good`,
    details: $localize`Show or hide the details panel`,
    rename: $localize`Rename the item, or the items selected`,
    search: $localize`Go to the search box`,
    filter: $localize`Filter the folder by name`,
    parent: $localize`Open the parent folder`,
    previousFolder: $localize`Open the folder before this one`,
    nextFolder: $localize`Open the folder after this one`,
    escape: $localize`Clear the selection`,
};

const TIMELINE_LABELS: Labels<typeof TIMELINE_KEYS> = {
    newerMonth: $localize`Go to the month after the one shown`,
    olderMonth: $localize`Go to the month before the one shown`,
    newerYear: $localize`Go to the year after the one shown`,
    olderYear: $localize`Go to the year before the one shown`,
};

const TREE_LABELS: Labels<typeof TREE_KEYS> = {
    previous: $localize`Go to the folder above (once a folder of the tree has the focus)`,
    next: $localize`Go to the folder below`,
    open: $localize`Open the folder in the tree, or go to the first folder in it`,
    close: $localize`Close the folder in the tree, or go to the folder it is in`,
    first: $localize`Go to the top of the tree`,
    last: $localize`Go to the last folder shown`,
    show: $localize`List the folder`,
};

const VIEWER_LABELS: Labels<typeof VIEWER_KEYS> = {
    previous: $localize`Show the previous file`,
    next: $localize`Show the next file`,
    close: $localize`Fit the picture to the screen again, else close the viewer`,
    zoom: $localize`Show the picture at its actual size, or fit it to the screen`,
    popOut: $localize`Move the video to a window of its own`,
    tags: $localize`Show the tags of the file`,
    edit: $localize`Edit the picture`,
    slideshow: $localize`Start the slideshow`,
    favourite: $localize`Add the file to your favourites, or take it out`,
    rate: $localize`Give the file that many stars`,
    unrate: $localize`Take the rating away`,
    cut: $localize`Cut the file, to move it with a paste`,
    copy: $localize`Copy the file, to copy it with a paste`,
    delete: $localize`Move the file to the trash`,
    deleteForGood: $localize`Delete the file for good`,
    properties: $localize`Show the properties`,
    rename: $localize`Rename the file`,
};

const SLIDESHOW_LABELS: Labels<typeof SLIDESHOW_KEYS> = {
    pause: $localize`Pause the slideshow, or play it on`,
    previous: $localize`Show the previous picture`,
    next: $localize`Show the next picture`,
    stop: $localize`Stop the slideshow`,
};

const PLAYER_LABELS: Labels<typeof PLAYER_KEYS> = {
    playPause: $localize`Play or pause`,
    back: $localize`Go back a few seconds`,
    forward: $localize`Go forward a few seconds`,
    mute: $localize`Turn the sound off or on`,
    loop: $localize`Play in a loop, or stop looping`,
    fullscreen: $localize`Show the video full screen, or leave full screen`,
    saveFrame: $localize`Save the picture shown as a PNG file`,
    cinema: $localize`Turn cinema mode on or off`,
    closeSpeeds: $localize`Close the list of speeds`,
};

const AUDIO_LABELS: Labels<typeof AUDIO_KEYS> = {
    playPause: PLAYER_LABELS.playPause,
    back: PLAYER_LABELS.back,
    forward: PLAYER_LABELS.forward,
    mute: PLAYER_LABELS.mute,
    loop: PLAYER_LABELS.loop,
    closeSpeeds: PLAYER_LABELS.closeSpeeds,
};

const TEXT_LABELS: Labels<typeof TEXT_KEYS> = {
    edit: $localize`Start editing the file`,
    save: $localize`Save the file`,
    saveCopy: $localize`Save a copy of the file`,
    find: $localize`Find a word in the text`,
    goToLine: $localize`Go to a line`,
    findNext: $localize`Go to the next match`,
    findPrevious: $localize`Go to the previous match`,
    larger: $localize`Make the text larger`,
    smaller: $localize`Make the text smaller`,
    resetSize: $localize`Give the text its usual size again`,
};

/** The tools (`tool`) are listed each by its own name (`EditorTool.label`). */
const EDITOR_LABELS: Labels<Omit<typeof EDITOR_KEYS, 'tool'>> = {
    saveCopy: $localize`Save a copy of the picture where you saved the last one`,
    saveOver: $localize`Save over the picture, if you may`,
    undo: $localize`Undo the last edit`,
    redo: $localize`Redo the edit undone`,
    applyCrop: $localize`Crop the picture to the frame`,
    zoomIn: $localize`Zoom in`,
    zoomOut: $localize`Zoom out`,
    fit: $localize`Fit the picture to the window`,
    flipAspect: $localize`Turn the crop's ratio round`,
    deleteEdit: $localize`Take out the shape or the text selected`,
};

const MINI_LABELS: Labels<typeof MINI_PLAYER_KEYS> = {
    playPause: $localize`Play or pause the music player`,
    previous: $localize`Play the previous track of the queue`,
    next: $localize`Play the next track of the queue`,
    queue: $localize`Show or hide the queue`,
    closeQueue: $localize`Close the queue`,
};

const GLOBAL_LABELS: Labels<typeof GLOBAL_KEYS> = {
    undo: $localize`Undo your last action`,
    menu: $localize`Open the menu of the item that has the focus`,
    sheet: $localize`Show the keys that you can use on the page`,
    palette: $localize`Find a folder, an action or a page of the administration`,
};

/** An area's bindings and what each one does. */
export interface AreaKeys {
    readonly keys: KeyRegistry;
    readonly labels: Readonly<Record<string, string>>;
}

/** Every area's keys, in the order of the sheet. */
export const AREA_KEYS: Readonly<Record<SheetArea, AreaKeys>> = {
    listing: { keys: LISTING_KEYS, labels: LISTING_LABELS },
    timeline: { keys: TIMELINE_KEYS, labels: TIMELINE_LABELS },
    tree: { keys: TREE_KEYS, labels: TREE_LABELS },
    viewer: { keys: VIEWER_KEYS, labels: VIEWER_LABELS },
    slideshow: { keys: SLIDESHOW_KEYS, labels: SLIDESHOW_LABELS },
    video: { keys: PLAYER_KEYS, labels: PLAYER_LABELS },
    audio: { keys: AUDIO_KEYS, labels: AUDIO_LABELS },
    text: { keys: TEXT_KEYS, labels: TEXT_LABELS },
    editor: { keys: EDITOR_KEYS, labels: EDITOR_LABELS },
    mini: { keys: MINI_PLAYER_KEYS, labels: MINI_LABELS },
    global: { keys: GLOBAL_KEYS, labels: GLOBAL_LABELS },
};
