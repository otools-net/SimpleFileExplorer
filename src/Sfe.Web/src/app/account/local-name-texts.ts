import { LocalNameState } from '../core/models/access.models';

/** The name announced when none is set. */
export const DEFAULT_LOCAL_NAME = 'sfe';

/**
 * What the installation page says about the name announcer since the server started; null when there is nothing to
 * say (off, or checking the name for a second).
 * @param state The announcer's state.
 * @param origin The address that devices open, e.g. `http://sfe.local:5080`.
 */
export function localNameNote(state: LocalNameState, origin: string): string | null {
    switch (state) {
        case 'announced':
            return $localize`Devices on your network find SFE at ${origin}:origin:.`;
        case 'conflict':
            return $localize`Another device on your network already uses this name, so SFE doesn't announce it. \
Choose another name, then start SFE again.`;
        case 'container':
            return $localize`SFE runs in a container. Multicast rarely gets out of a container, \
so SFE doesn't announce the name.`;
        case 'localMode':
            return $localize`SFE was in Local mode when it started, so it doesn't announce the name. \
It will after SFE starts again in External mode.`;
        case 'noLocalNetwork':
            return $localize`SFE doesn't listen on an address of your local network, so it doesn't announce the name.`;
        case 'invalidName':
            return $localize`The name in the server's configuration isn't a valid name, so SFE doesn't announce it.`;
        case 'failed':
            return $localize`SFE couldn't use the port that names on the network need (UDP 5353). \
The server's log says why.`;
        default:
            return null;
    }
}
