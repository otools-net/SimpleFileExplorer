namespace Otools.Net.Sfe.Core.Search;

// The terms of SearchQuery that each have a type of their own to read them.
public sealed partial record SearchQuery
{
    /// <summary>
    /// Adds a mark, health, photo details, music or description filter (each read by its own type); false when the
    /// token is none of them. Malformed ones are ignored.
    /// </summary>
    private static bool AddTermOfItsOwn(string token, Filters filters)
    {
        if (MarkFilter.IsMarkTerm(token))
        {
            if (MarkFilter.TryParse(token, out var mark))
                filters.Marks.Add(mark);
        }
        else if (HealthFilter.IsHealthTerm(token))
        {
            if (HealthFilter.TryParse(token, out var health))
                filters.Health.Add(health);
        }
        else if (PhotoFilter.IsPhotoTerm(token))
        {
            if (PhotoFilter.TryParse(token, out var photo))
                filters.Photos.Add(photo);
        }
        else if (MusicFilter.IsMusicTerm(token))
        {
            if (MusicFilter.TryParse(token, out var music))
                filters.Music.Add(music);
        }
        else if (NoteFilter.IsNoteTerm(token))
        {
            if (NoteFilter.TryParse(token, out var note))
                filters.Notes.Add(note);
        }
        else
        {
            return false;
        }
        return true;
    }
}
