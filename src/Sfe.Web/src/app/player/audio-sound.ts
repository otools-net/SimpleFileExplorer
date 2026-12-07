/** How loud and how fast the mini player plays: kept from one track of the queue to the next. */
export interface AudioSound {
    volume: number;
    muted: boolean;
    rate: number;
}

/** A new track of the queue plays as the one before did. */
export function useSound(audio: HTMLAudioElement, sound: AudioSound | null): void {
    if (!sound) return;
    audio.volume = Math.max(0, Math.min(1, sound.volume));
    audio.muted = sound.muted;
    audio.playbackRate = sound.rate;
}

/** The volume, mute and speed set on `audio` now, kept in `sound` for the next track. */
export function soundOf(audio: HTMLAudioElement, sound: AudioSound | null): void {
    if (!sound) return;
    sound.volume = audio.volume;
    sound.muted = audio.muted;
    sound.rate = audio.playbackRate;
}

/** Starts `audio` at `seconds` once its length is known (0: nothing to do). */
export function startFrom(audio: HTMLAudioElement, seconds: number): void {
    if (!(seconds > 0)) return;
    const seek = () => {
        audio.currentTime = Number.isFinite(audio.duration) ? Math.min(seconds, audio.duration) : seconds;
    };
    if (audio.readyState >= HTMLMediaElement.HAVE_METADATA) seek();
    else audio.addEventListener('loadedmetadata', seek, { once: true });
}
