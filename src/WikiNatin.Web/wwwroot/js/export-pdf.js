// Makes a PDF of a page, a section or a space in the browser and downloads it, so the server needs no program for that.
// The text comes from the server, only with what the person can view, and pdfmake lays it out.

const ink = "#1f2937";
const gray = "#6b7280";
const line = "#d1d5db";
const blue = "#1868db";
const soft = "#f0f0f1";
const pageWidth = 515; // A4 without the margins, in points.

// The same as in components.css.
const callouts = {
    info: { color: blue, fill: "#eff6ff", icon: "info" },
    tip: { color: "#166534", fill: "#f0fdf4", icon: "lightbulb" },
    warning: { color: "#92400e", fill: "#fffbeb", icon: "triangle-alert" },
    danger: { color: "#991b1b", fill: "#fef2f2", icon: "octagon-alert" },
};

const inline = {
    strong: { bold: true },
    em: { italics: true },
    u: { decoration: "underline" },
    s: { decoration: "lineThrough" },
    code: { font: "Mono", fontSize: 9.5, background: soft },
};

// Paper is white, so these are the light ones of tokens.css, the first of the two there.
const getColor = (token) => getComputedStyle(document.documentElement).getPropertyValue(token).match(/#[0-9a-f]{6}/i)?.[0];
const colored = {
    span: (color) => ({ color: getColor(`--color-text-${color}`) }),
    mark: (color) => ({ background: getColor(`--color-mark-${color}`) }),
};

const headings = { h2: 15, h3: 12.5, h4: 11 };

// An emoji, with the parts that belong to it. Inter doesn't have them.
const emoji = /(\p{Extended_Pictographic}(?:[\u{FE0F}\u{1F3FB}-\u{1F3FF}]|\u200D\p{Extended_Pictographic})*|[\u{1F1E6}-\u{1F1FF}]{2})/u;

const button = document.getElementById("export-pdf");
const busy = document.getElementById("export-pdf-busy");
const problems = {
    tooBig: document.getElementById("export-pdf-too-big"),
    failed: document.getElementById("export-pdf-failed"),
};

button.addEventListener("click", async () => {
    problems.tooBig.hidden = problems.failed.hidden = true;
    busy.hidden = false;
    button.disabled = true;
    try {
        const response = await fetch(button.dataset.content);
        if (response.status === 413) {
            problems.tooBig.hidden = false;
        } else if (!response.ok || response.redirected) {
            problems.failed.hidden = false; // Also when someone isn't signed in anymore.
        } else {
            const content = await response.json();
            await createPdf(await writeDocument(content), emoji.test(JSON.stringify(content))).download(content.fileName);
        }
    } catch (error) {
        console.error(error);
        problems.failed.hidden = false;
    } finally {
        busy.hidden = true;
        button.disabled = false;
    }
});

function createPdf(definition, hasEmoji) {
    const font = (name) => new URL(`../fonts/pdf/${name}.ttf`, import.meta.url).href;
    const same = (name) => ({ normal: font(name), bold: font(name), italics: font(name), bolditalics: font(name) });
    pdfMake.setUrlAccessPolicy((url) => new URL(url).origin === location.origin);
    pdfMake.setFonts({
        Inter: {
            normal: font("Inter-Regular"),
            bold: font("Inter-Bold"),
            italics: font("Inter-Italic"),
            bolditalics: font("Inter-BoldItalic"),
        },
        Mono: same("DejaVuSansMono"),
        ...(hasEmoji ? { Emoji: same("NotoEmoji") } : {}), // Big, and most pages have none.
    });
    return pdfMake.createPdf(definition);
}

async function writeDocument(content) {
    const pages = new Set(content.items.filter((item) => item.html !== null).map((item) => item.id));
    const parts = [];
    if (!content.isPage) {
        parts.push(
            { text: write(content.name), fontSize: 22, bold: true, margin: [0, 0, 0, 4] },
            { text: button.dataset.contents, color: gray, margin: [0, 0, 0, 12] },
            ...content.items.map((item) => (item.html === null
                ? { text: write(item.title), bold: true, margin: [item.depth * 14, 0, 0, 4] }
                : {
                    columns: [
                        { text: write(item.title, { linkToDestination: `page-${item.id}` }), width: "*" },
                        { text: [{ pageReference: `page-${item.id}` }], alignment: "right", color: gray, width: 40 },
                    ],
                    margin: [item.depth * 14, 0, 0, 4],
                })));
    }

    const above = []; // The sections around the page.
    for (const item of content.items) {
        above.length = Math.min(above.length, item.depth);
        if (item.html === null) {
            above.push(item.title);
            continue;
        }

        if (above.length > 0) {
            parts.push({ text: write(above.join(" › ")), fontSize: 9, color: gray, pageBreak: "before" });
        }

        parts.push({
            text: write(item.title),
            id: `page-${item.id}`,
            fontSize: 20,
            bold: true,
            lineHeight: 1.15,
            margin: [0, 0, 0, item.tags.length > 0 ? 3 : 10],
            ...(above.length === 0 && parts.length > 0 ? { pageBreak: "before" } : {}),
        });
        if (item.tags.length > 0) {
            const line = button.dataset.tags.replace("{0}", () => item.tags.join(", "));
            parts.push({ text: write(line), fontSize: 9, color: gray, margin: [0, 0, 0, 10] });
        }

        const body = new DOMParser().parseFromString(item.html, "text/html").body;
        await loadImages(body);
        parts.push(...await writeBlocks(body, {}, pageWidth, pages));
        if (item.attachments.length > 0) {
            parts.push(
                { text: button.dataset.attachments, fontSize: headings.h3, bold: true, margin: [0, 12, 0, 4], headlineLevel: 1 },
                ...item.attachments.map((file) => ({
                    text: write(file.name, { link: `${location.origin}/files/${file.id}`, color: blue }), margin: [0, 0, 0, 4] })));
        }
    }

    return {
        pageSize: "A4",
        pageMargins: [40, 45, 40, 50],
        info: { title: content.name },
        defaultStyle: { font: "Inter", fontSize: 10.5, lineHeight: 1.3, color: ink },
        content: parts,
        footer: (page, count) => ({
            columns: [
                { text: write(content.name), noWrap: true, width: "*" },
                { text: `${page} / ${count}`, alignment: "right", width: 60 },
            ],
            margin: [40, 18, 40, 0],
            fontSize: 8,
            color: gray,
        }),
        // A heading alone at the bottom goes to the next page.
        pageBreakBefore: (node, nodes) => node.headlineLevel === 1 && nodes.getFollowingNodesOnPage().length === 0
            && nodes.getNodesOnNextPage().length > 0,
    };
}

// The words, with emoji in their own font, and long addresses that may break anywhere.
function write(words, style = {}) {
    return words.split(emoji).flatMap((part, index) => {
        if (index % 2 === 1) {
            return [{ text: part.replace(/[\uFE0F\u200D]/g, ""), ...style, font: "Emoji" }];
        }

        return part.split(/(\S{25,})/).filter(Boolean).map((piece) =>
            ({ text: piece, ...style, ...(/^\S{25,}$/.test(piece) ? { wordBreak: "break-all" } : {}) }));
    });
}

// The blocks inside an element, and the text between them. Width is the room they have, for images.
async function writeBlocks(element, style, width, pages) {
    const blocks = [];
    let words = [];
    const finish = () => {
        while (words.length > 0 && words.at(-1).text === "\n") {
            words.pop();
        }

        if (words.some((word) => word.text.trim() !== "")) {
            blocks.push({ text: words, margin: [0, 0, 0, 7] });
        }

        words = [];
    };

    for (const node of element.childNodes) {
        const name = node.localName;
        if (node.nodeType === Node.TEXT_NODE) {
            words.push(...write(node.data.replace(/\s+/g, " "), style));
        } else if (name === "br") {
            words.push({ text: "\n" });
        } else if (name in inline || name in colored || name === "a") {
            const inner = await writeBlocks(node, { ...style, ...(inline[name] ?? colored[name]?.(node.dataset.color) ?? getLink(node, pages)) }, width, pages);
            for (const block of inner) {
                if (Array.isArray(block.text)) {
                    words.push(...block.text);
                } else {
                    finish();
                    blocks.push(block);
                }
            }
        } else if (node.nodeType === Node.ELEMENT_NODE) {
            finish();
            blocks.push(...await writeBlock(node, name, style, width, pages));
        }
    }

    finish();
    return blocks;
}

async function writeBlock(node, name, style, width, pages) {
    if (name in headings) {
        const [heading] = await writeBlocks(node, { ...style, bold: true }, width, pages);
        return heading ? [{ ...heading, fontSize: headings[name], margin: [0, 9, 0, 5], headlineLevel: 1 }] : [];
    }

    if (name === "ul" || name === "ol") {
        const items = [];
        for (const item of node.children) {
            const blocks = await writeBlocks(item, style, width - 18, pages);
            items.push({ stack: blocks.length > 0 ? closeUp(blocks, 3) : [""] });
        }

        return [{ [name]: items, start: Number(node.getAttribute("start")) || 1, margin: [0, 0, 0, 6] }];
    }

    if (name === "pre") {
        const text = node.textContent.replace(/\n$/, "").replaceAll("\t", "    ");
        return [frame([{
            text: text.split("\n").map((row) => ({ text: `${row}\n`, wordBreak: /\S{60,}/.test(row) ? "break-all" : "normal" })),
            font: "Mono", fontSize: 9, preserveLeadingSpaces: true,
        }], soft)];
    }

    if (name === "aside") {
        const kind = callouts[node.dataset.kind] ?? callouts.info;
        const blocks = closeUp(await writeBlocks(node, style, width - 45, pages), 0);
        const icon = { svg: await getIcon(kind.icon, kind.color), width: 12, margin: [0, 1.5, 0, 0] };
        return [frame([{ columns: [icon, { stack: blocks, width: "*" }], columnGap: 8 }], kind.fill, kind.color)];
    }

    if (name === "blockquote") {
        return [frame(closeUp(await writeBlocks(node, { ...style, color: gray }, width - 20, pages), 0), null, line)];
    }

    if (name === "img") {
        return node.dataset.pdf ? [writeImage(node, width)] : [];
    }

    if (name === "table") {
        return await writeTable(node, style, width, pages);
    }

    if (name === "hr") {
        return [{ canvas: [{ type: "line", x1: 0, y1: 0, x2: width, y2: 0, lineWidth: 0.7, lineColor: line }], margin: [0, 6, 0, 12] }];
    }

    return await writeBlocks(node, style, width, pages);
}

// The last block of a box has less space under it, because the box has its own.
function closeUp(blocks, space) {
    const last = blocks.at(-1);
    if (last?.margin) {
        // A box inside a list item keeps some distance to the next item.
        last.margin = [last.margin[0], last.margin[1], last.margin[2], last.table && space > 0 ? 8 : space];
    }

    return blocks;
}

// A box over the whole width, with a color behind it or a bar at the left.
function frame(blocks, fill, bar) {
    return {
        table: { widths: ["*"], body: [[{ stack: blocks, fillColor: fill, margin: [bar ? 7 : 6, 5, 4, 4] }]] },
        layout: {
            hLineWidth: () => 0,
            vLineWidth: (index) => (bar && index === 0 ? 2.5 : 0),
            vLineColor: () => bar,
        },
        margin: [0, 3, 0, 10],
    };
}

function writeImage(image, width) {
    const share = (parseInt(image.getAttribute("width"), 10) || 100) / 100;
    const natural = Number(image.dataset.width) * 0.75; // Pixels to points.
    return {
        image: image.dataset.pdf,
        fit: [image.hasAttribute("width") ? width * share : Math.min(natural, width), 680],
        margin: [0, 3, 0, 10],
    };
}

async function writeTable(table, style, width, pages) {
    const rows = [...table.rows];
    const grid = rows.map(() => []);
    const cells = [];
    for (const [y, row] of rows.entries()) {
        let x = 0;
        for (const cell of row.cells) {
            while (grid[y][x]) {
                x++;
            }

            const isHead = cell.localName === "th";
            const rowSpan = Math.min(cell.rowSpan, rows.length - y);
            for (let down = 0; down < rowSpan; down++) {
                for (let right = 0; right < cell.colSpan; right++) {
                    grid[y + down][x + right] = {};
                }
            }

            const blocks = await writeBlocks(cell, isHead ? { ...style, bold: true } : style, 120, pages);
            grid[y][x] = {
                stack: blocks.length > 0 ? closeUp(blocks, 0) : [""],
                colSpan: cell.colSpan,
                rowSpan,
                fillColor: isHead ? "#fafafa" : null,
            };
            cells.push({ x, span: cell.colSpan, letters: countLetters(cell) });
            x += cell.colSpan;
        }
    }

    const columns = Math.max(0, ...grid.map((row) => row.length));
    if (columns === 0) {
        return [];
    }

    for (const row of grid) {
        for (let x = 0; x < columns; x++) {
            row[x] ??= {};
        }
    }

    // Many columns don't fit next to each other at the normal size.
    const size = columns > 10 ? 6 : columns > 6 ? 8 : 10;
    const side = columns > 10 ? 2 : columns > 6 ? 4 : 7;
    return [{
        table: { widths: getWidths(cells, columns, width - columns * (2 * side + 0.7) - 0.7, size), body: grid },
        fontSize: size,
        layout: {
            hLineColor: () => line,
            vLineColor: () => line,
            hLineWidth: () => 0.7,
            vLineWidth: () => 0.7,
            paddingLeft: () => side,
            paddingRight: () => side,
            paddingTop: () => 4,
            paddingBottom: () => 4,
        },
        margin: [0, 4, 0, 12],
    }];
}

// The longest text on one line. Anything else than text takes the room there is.
function countLetters(cell) {
    if (cell.querySelector("img, ul, ol, table, pre")) {
        return Infinity;
    }

    const parts = [...cell.querySelectorAll("p")];
    return Math.max(0, ...(parts.length > 0 ? parts : [cell]).map((part) => part.textContent.length));
}

// As wide as the longest text when everything fits. Otherwise short columns stay that wide, and the others share the rest.
function getWidths(cells, columns, room, size) {
    const wanted = Array(columns).fill(size * 2);
    for (const { x, span, letters } of cells.toSorted((one, two) => one.span - two.span)) {
        const now = wanted.slice(x, x + span).reduce((sum, value) => sum + value, 0);
        const more = Math.max(0, Math.min(room, letters * size * 0.62 + 4) - now) / span;
        for (let column = x; column < x + span; column++) {
            wanted[column] += more;
        }
    }

    const widths = Array(columns).fill(null);
    let left = room;
    for (let open = columns; open > 0;) {
        const share = left / open;
        const short = wanted.findIndex((value, x) => widths[x] === null && value <= share);
        if (short < 0) {
            return widths.map((value) => value ?? share);
        }

        widths[short] = wanted[short];
        left -= wanted[short];
        open--;
    }

    return widths;
}

// To a page in the same PDF when it is in it, and otherwise to the wiki or another site.
function getLink(link, pages) {
    const look = { color: blue, decoration: "underline" };
    const href = link.getAttribute("href");
    if (!href || !URL.canParse(href, location.origin)) {
        return {};
    }

    const url = new URL(href, location.origin);
    const id = url.origin === location.origin ? Number(url.pathname.match(/^\/pages\/([0-9]+)(\/|$)/)?.[1]) : 0;
    return pages.has(id) ? { ...look, linkToDestination: `page-${id}` } : { ...look, link: url.href };
}

// PDF has no WebP or GIF, so every image becomes a JPEG, or a PNG when something may shine through. No image is bigger than
// what a printer can show.
async function loadImages(body) {
    const most = 1600;
    for (const image of body.querySelectorAll("img")) {
        const address = image.getAttribute("src") ?? "";
        const response = /^\/files\/[0-9]+$/.test(address) ? await fetch(address) : null;
        if (!response?.ok) {
            continue; // Left out.
        }

        const blob = await response.blob();
        const picture = await createImageBitmap(blob).catch(() => null);
        if (picture === null) {
            continue;
        }

        const canvas = document.createElement("canvas");
        const scale = Math.min(1, most / Math.max(picture.width, picture.height));
        canvas.width = Math.max(1, Math.round(picture.width * scale));
        canvas.height = Math.max(1, Math.round(picture.height * scale));
        canvas.getContext("2d").drawImage(picture, 0, 0, canvas.width, canvas.height);
        image.dataset.width = picture.width;
        image.dataset.pdf = canvas.toDataURL(blob.type === "image/jpeg" ? "image/jpeg" : "image/png", 0.9);
        picture.close();
    }
}

const icons = new Map();

async function getIcon(name, color) {
    if (!icons.has(name)) {
        icons.set(name, await (await fetch(new URL(`../icons/${name}.svg`, import.meta.url))).text());
    }

    return icons.get(name).replaceAll("currentColor", color);
}
