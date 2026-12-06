// The office document samples (office-previews.md), written by make-formats.mjs into tests/samples/formats/: small
// but valid Word, Excel and OpenDocument files, each holding a thumbnail where its program keeps one. Written from the
// specifications (ECMA-376 Office Open XML, ISO/IEC 26300 OpenDocument), not by any office program; stored zips
// (make-zip.mjs), byte-identical at each run.
//
//   report.docx  headings, a bold word, a table, a link; docProps/thumbnail.jpeg named by the package's relationships
//   budget.xlsx  two sheets of numbers and words, a formula with its value; docProps/thumbnail.jpeg
//   letter.odt   a paragraph; Thumbnails/thumbnail.png
//   budget.ods   one sheet; Thumbnails/thumbnail.png
//   slides.pptx  only a thumbnail (SFE shows a presentation by its thumbnail): docProps/thumbnail.jpeg

const XML = '<?xml version="1.0" encoding="UTF-8" standalone="yes"?>\n';
const PKG = 'http://schemas.openxmlformats.org/package/2006';
const REL = 'http://schemas.openxmlformats.org/officeDocument/2006/relationships';
const W = 'http://schemas.openxmlformats.org/wordprocessingml/2006/main';
const S = 'http://schemas.openxmlformats.org/spreadsheetml/2006/main';
const THUMBNAIL = `${PKG}/relationships/metadata/thumbnail`;

/** The samples, as `{ name, entries }` for `writeZip`, around the two thumbnails given (JPEG and PNG bytes). */
export function officeSamples(jpeg, png) {
    return [
        { name: 'report.docx', entries: docx(jpeg) },
        { name: 'budget.xlsx', entries: xlsx(jpeg) },
        { name: 'letter.odt', entries: odf('text', png, odtBody()) },
        { name: 'budget.ods', entries: odf('spreadsheet', png, odsBody()) },
        { name: 'slides.pptx', entries: thumbnailOnly(jpeg) },
    ];
}

function contentTypes(overrides) {
    const parts = overrides.map(([part, type]) => `<Override PartName="${part}" ContentType="${type}"/>`).join('');
    return `${XML}<Types xmlns="${PKG}/content-types"><Default Extension="rels" `
        + 'ContentType="application/vnd.openxmlformats-package.relationships+xml"/>'
        + '<Default Extension="xml" ContentType="application/xml"/>'
        + `<Default Extension="jpeg" ContentType="image/jpeg"/>${parts}</Types>`;
}

function relationships(list) {
    const items = list.map(([id, type, target, external]) =>
        `<Relationship Id="${id}" Type="${type}" Target="${target}"${external ? ' TargetMode="External"' : ''}/>`);
    return `${XML}<Relationships xmlns="${PKG}/relationships">${items.join('')}</Relationships>`;
}

function docx(jpeg) {
    const paragraph = (text, style) =>
        `<w:p>${style ? `<w:pPr><w:pStyle w:val="${style}"/></w:pPr>` : ''}<w:r><w:t xml:space="preserve">${text}</w:t></w:r></w:p>`;
    const cell = text => `<w:tc><w:p><w:r><w:t>${text}</w:t></w:r></w:p></w:tc>`;
    const row = (...cells) => `<w:tr>${cells.map(cell).join('')}</w:tr>`;
    const body = [
        paragraph('Mountain hut report', 'Title'),
        paragraph('The trip', 'Heading1'),
        '<w:p><w:r><w:t xml:space="preserve">We stayed three nights at the hut. The weather was </w:t></w:r>'
            + '<w:r><w:rPr><w:b/></w:rPr><w:t>sunny</w:t></w:r><w:r><w:t xml:space="preserve"> every day.</w:t></w:r></w:p>',
        '<w:tbl><w:tblPr><w:tblStyle w:val="TableGrid"/><w:tblW w:w="0" w:type="auto"/></w:tblPr>'
            + `${row('Day', 'Walk')}${row('Monday', 'Lake')}${row('Tuesday', 'Summit')}</w:tbl>`,
        `<w:p><w:hyperlink r:id="rId9"><w:r><w:t>The hut's page</w:t></w:r></w:hyperlink></w:p>`,
        // An A4 page with 2 cm margins.
        '<w:sectPr><w:pgSz w:w="11906" w:h="16838"/>'
            + '<w:pgMar w:top="1134" w:right="1134" w:bottom="1134" w:left="1134"/></w:sectPr>',
    ].join('');
    const document = `${XML}<w:document xmlns:w="${W}" xmlns:r="${REL}"><w:body>${body}</w:body></w:document>`;
    const styles = `${XML}<w:styles xmlns:w="${W}">`
        + '<w:style w:type="paragraph" w:styleId="Title"><w:name w:val="Title"/><w:rPr><w:b/><w:sz w:val="48"/></w:rPr></w:style>'
        + '<w:style w:type="paragraph" w:styleId="Heading1"><w:name w:val="heading 1"/><w:rPr><w:b/><w:sz w:val="32"/></w:rPr></w:style>'
        + '<w:style w:type="table" w:styleId="TableGrid"><w:name w:val="Table Grid"/><w:tblPr><w:tblBorders>'
        + ['top', 'left', 'bottom', 'right', 'insideH', 'insideV'].map(side => `<w:${side} w:val="single" w:sz="4" w:space="0" w:color="808080"/>`).join('')
        + '</w:tblBorders></w:tblPr></w:style></w:styles>';
    return [
        { name: '[Content_Types].xml', data: contentTypes([
            ['/word/document.xml', 'application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml'],
            ['/word/styles.xml', 'application/vnd.openxmlformats-officedocument.wordprocessingml.styles+xml'],
        ]) },
        { name: '_rels/.rels', data: relationships([
            ['rId1', `${REL}/officeDocument`, 'word/document.xml'],
            ['rId2', THUMBNAIL, 'docProps/thumbnail.jpeg'],
        ]) },
        { name: 'word/_rels/document.xml.rels', data: relationships([
            ['rId1', `${REL}/styles`, 'styles.xml'],
            ['rId9', `${REL}/hyperlink`, 'https://example.com/hut', true],
        ]) },
        { name: 'word/document.xml', data: document },
        { name: 'word/styles.xml', data: styles },
        { name: 'docProps/thumbnail.jpeg', data: jpeg },
    ];
}

function xlsx(jpeg) {
    const cell = (ref, value) => typeof value === 'number'
        ? `<c r="${ref}"><v>${value}</v></c>`
        : value.startsWith('=')
            ? `<c r="${ref}"><f>${value.slice(1)}</f><v>${value === '=SUM(B2:B4)' ? 255 : 0}</v></c>`
            : `<c r="${ref}" t="inlineStr"><is><t>${value}</t></is></c>`;
    const sheet = rows => `${XML}<worksheet xmlns="${S}"><sheetData>${rows.map((cells, i) =>
        `<row r="${i + 1}">${cells.map((value, j) => cell(`${'AB'[j]}${i + 1}`, value)).join('')}</row>`).join('')}`
        + '</sheetData></worksheet>';
    const sheetType = 'application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml';
    return [
        { name: '[Content_Types].xml', data: contentTypes([
            ['/xl/workbook.xml', 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml'],
            ['/xl/worksheets/sheet1.xml', sheetType],
            ['/xl/worksheets/sheet2.xml', sheetType],
        ]) },
        { name: '_rels/.rels', data: relationships([
            ['rId1', `${REL}/officeDocument`, 'xl/workbook.xml'],
            ['rId2', THUMBNAIL, 'docProps/thumbnail.jpeg'],
        ]) },
        { name: 'xl/workbook.xml', data: `${XML}<workbook xmlns="${S}" xmlns:r="${REL}"><sheets>`
            + '<sheet name="Costs" sheetId="1" r:id="rId1"/><sheet name="People" sheetId="2" r:id="rId2"/></sheets></workbook>' },
        { name: 'xl/_rels/workbook.xml.rels', data: relationships([
            ['rId1', `${REL}/worksheet`, 'worksheets/sheet1.xml'],
            ['rId2', `${REL}/worksheet`, 'worksheets/sheet2.xml'],
        ]) },
        { name: 'xl/worksheets/sheet1.xml', data: sheet([
            ['What', 'Cost'], ['Hut', 180], ['Train', 60], ['Food', 15], ['Total', '=SUM(B2:B4)'],
        ]) },
        { name: 'xl/worksheets/sheet2.xml', data: sheet([['Name', 'Nights'], ['Ana', 3], ['Ben', 2]]) },
        { name: 'docProps/thumbnail.jpeg', data: jpeg },
    ];
}

function odtBody() {
    return '<office:text><text:h text:outline-level="1">A letter from the hut</text:h>'
        + '<text:p>We arrived on Monday. The view from the window is wonderful.</text:p></office:text>';
}

function odsBody() {
    const row = (...cells) => `<table:table-row>${cells.map(value => typeof value === 'number'
        ? `<table:table-cell office:value-type="float" office:value="${value}"><text:p>${value}</text:p></table:table-cell>`
        : `<table:table-cell office:value-type="string"><text:p>${value}</text:p></table:table-cell>`).join('')}</table:table-row>`;
    return `<office:spreadsheet><table:table table:name="Costs">${row('What', 'Cost')}${row('Hut', 180)}${row('Train', 60)}`
        + '</table:table></office:spreadsheet>';
}

/** An OpenDocument file of `kind` (text, spreadsheet): mimetype first and stored, manifest, content, thumbnail. */
function odf(kind, png, body) {
    const mime = `application/vnd.oasis.opendocument.${kind}`;
    const ns = 'urn:oasis:names:tc:opendocument:xmlns';
    const content = `${XML}<office:document-content xmlns:office="${ns}:office:1.0" xmlns:text="${ns}:text:1.0" `
        + `xmlns:table="${ns}:table:1.0" office:version="1.3"><office:body>${body}</office:body></office:document-content>`;
    const manifest = `${XML}<manifest:manifest xmlns:manifest="${ns}:manifest:1.0" manifest:version="1.3">`
        + `<manifest:file-entry manifest:full-path="/" manifest:media-type="${mime}"/>`
        + '<manifest:file-entry manifest:full-path="content.xml" manifest:media-type="text/xml"/>'
        + '<manifest:file-entry manifest:full-path="Thumbnails/thumbnail.png" manifest:media-type="image/png"/>'
        + '</manifest:manifest>';
    return [
        { name: 'mimetype', data: mime },
        { name: 'META-INF/manifest.xml', data: manifest },
        { name: 'content.xml', data: content },
        { name: 'Thumbnails/thumbnail.png', data: png },
    ];
}

function thumbnailOnly(jpeg) {
    return [
        { name: '[Content_Types].xml', data: contentTypes([]) },
        { name: '_rels/.rels', data: relationships([['rId2', THUMBNAIL, 'docProps/thumbnail.jpeg']]) },
        { name: 'docProps/thumbnail.jpeg', data: jpeg },
    ];
}
