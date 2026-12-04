import { PlayerTexts, playerTexts } from './player-texts';

/**
 * The audio player's texts: the video player's (`playerTexts`), except the hints that say what is played, which say
 * "the audio file" here; and the texts of what only the audio player has (its volume, Play next).
 */
export const audioTexts: PlayerTexts = {
    ...playerTexts,
    playHint: (paused: boolean) =>
        paused ? $localize`Play the audio file (K).` : $localize`Pause the audio file (K).`,
    loopHint: (looping: boolean) =>
        looping
            ? $localize`Stop playing the audio file again when it ends (R).`
            : $localize`Play the audio file again from the start each time it ends (R).`,
    speedHint: () => $localize`Choose how fast the audio file plays.`,
    rateHint: (rate: number) => $localize`Play the audio file at ${rate}:rate:× its normal speed.`,
};

/** What only the audio player has. */
export const audioOnlyTexts = {
    position: () => $localize`Position in the audio file`,
    controls: () => $localize`Audio controls`,
    volume: () => $localize`Volume`,
    volumeHint: () => $localize`Set how loud the audio file plays.`,
    speedMenu: () => $localize`Playback speed`,
    playNext: () => $localize`Play next`,
    playNextHint: (on: boolean) =>
        on
            ? $localize`Stop playing the next audio file of the listing when this one ends.`
            : $localize`Play the next audio file of the listing when this one ends.`,
};
