import {
    filterTerms,
    invalidFields,
    noFilters,
    readFilters,
    SearchFilters,
    splitTerms,
    writeFilters,
} from './filter-query';

describe('filter-query', () => {
    const filters = (changes: Partial<SearchFilters>): SearchFilters => ({ ...noFilters(), ...changes });

    it('splits on spaces outside quotes', () => {
        expect(splitTerms('cat  t:"Science Fiction" -e:mp4')).toEqual(['cat', 't:"Science Fiction"', '-e:mp4']);
    });

    it('reads the forms that the panel writes into its fields', () => {
        const read = readFilters(
            'holiday type:image TYPE:video taken:2024-07..2024-08 s:>=10mb s:<=2gb r:hr w:>=1920 h:>=1080 ' +
                'd:>=10m d:<=1:30:00 t:Cat tag:"Science Fiction" rating:>=4 fav:yes read:no camera:"X100V" ' +
                'artist:"Nina Simone" album:blue genre:jazz year:1990..1999',
        );

        expect(read.readable).toBe(true);
        expect(read.rest).toEqual(['holiday']);
        expect(read.filters).toEqual({
            types: ['image', 'video'],
            takenFrom: '2024-07',
            takenTo: '2024-08',
            sizeMin: '10mb',
            sizeMax: '2gb',
            level: 'hr',
            widthMin: '1920',
            heightMin: '1080',
            durationMin: '10m',
            durationMax: '1:30:00',
            tags: ['Cat', 'Science Fiction'],
            rating: '>=4',
            favourite: 'yes',
            watched: 'no',
            camera: 'X100V',
            artist: 'Nina Simone',
            album: 'blue',
            genre: 'jazz',
            year: '1990..1999',
        });
    });

    it('leaves every other term untouched, in its order', () => {
        const query = '*holiday -t:Cat e:mp4 s:>1gb taken:<2024 rating:5 health:temp -fav:yes s:>=1mb s:>=2mb';

        const read = readFilters(query);

        expect(read.rest).toEqual([
            '*holiday',
            '-t:Cat',
            'e:mp4',
            's:>1gb',
            'taken:<2024',
            'rating:5',
            'health:temp',
            '-fav:yes',
            's:>=2mb',
        ]);
        expect(read.filters.sizeMin).toBe('1mb');
        expect(writeFilters(read.filters, read.rest)).toBe(query.replace(' s:>=1mb', '') + ' s:>=1mb');
    });

    it('reads a day taken, or one end of a period', () => {
        expect(readFilters('taken:2024').filters).toMatchObject({ takenFrom: '2024', takenTo: '2024' });
        expect(readFilters('taken:>=2024-07').filters).toMatchObject({ takenFrom: '2024-07', takenTo: '' });
        expect(readFilters('taken:<=2023').filters).toMatchObject({ takenFrom: '', takenTo: '2023' });
        expect(readFilters('taken:yesterday').rest).toEqual(['taken:yesterday']);
    });

    it('does not read a search with alternatives', () => {
        const read = readFilters('cat, dog type:image');

        expect(read.readable).toBe(false);
        expect(read.filters).toEqual(noFilters());
    });

    it('writes the fields as terms, quoting values with spaces and leaving out what it cannot read', () => {
        const written = filters({
            types: ['audio'],
            takenFrom: '2024',
            sizeMin: 'ten',
            tags: ['Home made'],
            artist: 'Nina Simone',
            year: '>=2000',
            favourite: 'no',
        });

        expect(invalidFields(written)).toEqual(['sizeMin']);
        expect(filterTerms(written)).toEqual([
            'type:audio',
            'taken:>=2024',
            't:"Home made"',
            'fav:no',
            'artist:"Nina Simone"',
            'year:>=2000',
        ]);
        expect(writeFilters(filters({ takenFrom: '2024', takenTo: '2024' }), ['cat'])).toBe('cat taken:2024');
        expect(writeFilters(filters({ takenTo: '2024-07-14' }), [])).toBe('taken:<=2024-07-14');
    });

    it('reads back what it writes', () => {
        const all = filters({
            types: ['video', 'other'],
            takenFrom: '2020',
            takenTo: '2024-12-31',
            sizeMax: '700mb',
            level: 'lr',
            durationMin: '90s',
            tags: ['Cat', 'Science Fiction'],
            rating: 'none',
            watched: 'yes',
            camera: 'iPhone 15',
            genre: 'Hard Rock',
        });

        const read = readFilters(writeFilters(all, ['clip', '-e:mkv']));

        expect(read.filters).toEqual(all);
        expect(read.rest).toEqual(['clip', '-e:mkv']);
    });
});
