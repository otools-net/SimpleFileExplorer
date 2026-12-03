/* Reading form controls from their events in templates: `(input)="name.set(valueOf($event))"`. */

/** The value of the input, text area or select the event came from. */
export function valueOf(event: Event): string {
    return (event.target as HTMLInputElement | HTMLTextAreaElement | HTMLSelectElement).value;
}

/** Whether the checkbox the event came from is checked. */
export function checkedOf(event: Event): boolean {
    return (event.target as HTMLInputElement).checked;
}
