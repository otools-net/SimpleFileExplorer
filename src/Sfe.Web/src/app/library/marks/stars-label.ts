/** "No rating", "1 star", "2 stars"…: a rating in words. */
export function starsLabel(stars: number): string {
    if (!stars) return $localize`No rating`;
    return stars === 1 ? $localize`1 star` : $localize`${stars}:count: stars`;
}
