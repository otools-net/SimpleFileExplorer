import { cameraText, exposureText, offsetText, placeText, takenText } from './photo-texts';
import { PhotoProperties } from '../file.models';

const none: PhotoProperties = {
    takenAt: null,
    takenAtOffset: null,
    cameraMake: null,
    cameraModel: null,
    lens: null,
    exposureSeconds: null,
    fNumber: null,
    iso: null,
    focalLength: null,
    latitude: null,
    longitude: null,
    title: null,
    keywords: [],
    fromFile: true,
};

describe('photo details in words', () => {
    it("shows the camera's clock as it was, whatever the browser's zone", () => {
        const shown = new Intl.DateTimeFormat(undefined, { dateStyle: 'long', timeStyle: 'medium', timeZone: 'UTC' });
        expect(takenText('2024-12-31T23:30:00', null)).toBe(shown.format(Date.UTC(2024, 11, 31, 23, 30)));
        expect(takenText('2024-07-14T10:30:15', 60)).toContain('(UTC+01:00)');
        expect(takenText(null, null)).toBe('');
        expect(offsetText(-210)).toBe('UTC−03:30');
        expect(offsetText(0)).toBe('UTC');
    });

    it('names the camera once, and puts the settings in one line', () => {
        expect(cameraText('Canon', 'Canon EOS 5D')).toBe('Canon EOS 5D');
        expect(cameraText('FUJIFILM', 'X100V')).toBe('FUJIFILM X100V');
        expect(cameraText(null, 'Pixel 6')).toBe('Pixel 6');
        expect(exposureText({ ...none, exposureSeconds: 2, iso: 100 })).toBe('2 s · ISO 100');
        expect(exposureText({ ...none, exposureSeconds: 1 / 60, fNumber: 1.8 })).toBe('1/60 s · f/1.8');
        expect(exposureText(none)).toBe('');
    });

    it('shows the place as coordinates, north or south and east or west', () => {
        expect(placeText(-33.8568, 151.2153)).toBe('33.85680° S, 151.21530° E');
        expect(placeText(null, null)).toBe('');
    });
});
