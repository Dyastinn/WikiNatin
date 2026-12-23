import { Editor, Node, Placeholder, StarterKit, TableKit } from "../lib/tiptap/tiptap.js";
import { createPictureEvents, Picture, startPictures } from "./editor-images.js";
import "./menu.js";

// Tiptap's own extensions that our file only has inside StarterKit.
function findInKit(name) {
    return StarterKit.config.addExtensions.call({ options: {} }).find((extension) => extension.name === name);
}

// Numbered like in Word. The title of the page is h1, so Heading 1 is h2, Heading 2 is h3 and Heading 3 is h4.
const Heading = findInKit("heading").extend({
    addKeyboardShortcuts() {
        return Object.fromEntries(this.options.levels.map((level, index) =>
            [`Mod-Alt-${index + 1}`, () => this.editor.commands.toggleHeading({ level })]));
    },
    addInputRules() {
        return this.parent().map((rule, index) => Object.assign(rule, { find: new RegExp(`^#{${index + 1}}\\s$`) }));
    },
}).configure({ levels: [2, 3, 4] });

// Text from Word starts with h1. All its headings go down one, so Heading 1 stays Heading 1.
function shiftHeadings(html) {
    const { body } = new DOMParser().parseFromString(html, "text/html");
    if (!body.querySelector("h1") || body.querySelector("[data-pm-slice]")) {
        return html; // The second is text from an editor of ours.
    }

    for (const heading of body.querySelectorAll("h1, h2, h3, h4, h5, h6")) {
        const lower = document.createElement(`h${Math.min(Number(heading.localName[1]) + 1, 4)}`);
        lower.append(...heading.childNodes);
        heading.replaceWith(lower);
    }
    return body.innerHTML;
}

// A colored box: <aside data-kind="info">.
const Callout = Node.create({
    name: "callout",
    group: "block",
    content: "block+",
    defining: true,
    addAttributes: () => ({
        kind: {
            default: "info",
            parseHTML: (element) => element.dataset.kind,
            renderHTML: ({ kind }) => ({ "data-kind": kind }),
        },
    }),
    parseHTML: () => [{ tag: "aside" }],
    renderHTML: ({ HTMLAttributes }) => ["aside", HTMLAttributes, 0],
});

// Colored text is <span data-color="red">, and a highlight is <mark data-color="yellow">. Only the name of the color is
// kept, so it is readable in light and dark. Our Tiptap file has no Mark of its own, so it comes from the bold one.
const Mark = findInKit("bold").constructor;
const colorAttribute = {
    color: {
        parseHTML: (element) => element.dataset.color,
        renderHTML: ({ color }) => ({ "data-color": color }),
    },
};
const isOurColor = (element) => document.querySelector(`.editor-color[data-color="${CSS.escape(element.dataset.color ?? "")}"]`) !== null;

const Highlight = Mark.create({
    name: "highlight",
    addAttributes: () => ({
        color: { ...colorAttribute.color, parseHTML: (element) => (isOurColor(element) ? element.dataset.color : "yellow") },
    }),
    parseHTML: () => [{ tag: "mark" }],
    renderHTML: ({ HTMLAttributes }) => ["mark", HTMLAttributes, 0],
    addKeyboardShortcuts() {
        return { "Mod-Shift-h": () => this.editor.commands.toggleMark("highlight", { color: "yellow" }) };
    },
});

const TextColor = Mark.create({
    name: "textColor",
    addAttributes: () => colorAttribute,
    parseHTML: () => [{ tag: "span[data-color]", getAttrs: (element) => isOurColor(element) && null }],
    renderHTML: ({ HTMLAttributes }) => ["span", HTMLAttributes, 0],
});

// Outside a table these do nothing, so the keys keep their normal use there.
const Tables = TableKit.extend({
    addKeyboardShortcuts() {
        return {
            "Alt-Shift-Enter": () => !isInTable(this.editor) && this.editor.commands.insertTable(newTable),
            "Alt-Shift-ArrowDown": () => this.editor.commands.addRowAfter(),
            "Alt-Shift-ArrowUp": () => this.editor.commands.addRowBefore(),
            "Alt-Shift-ArrowRight": () => this.editor.commands.addColumnAfter(),
            "Alt-Shift-ArrowLeft": () => this.editor.commands.addColumnBefore(),
            "Alt-Shift-Backspace": () => this.editor.commands.deleteRow(),
            "Alt-Shift-Delete": () => this.editor.commands.deleteColumn(),
        };
    },
});
const newTable = { rows: 3, cols: 3, withHeaderRow: true };

// What each tool does. Color is only for the tools that have one. isActive shows it as pressed, and canRun turns it off when it does nothing here.
const isInTable = (editor) => editor.isActive("table");
const tools = {
    undo: { run: (chain) => chain.undo(), canRun: (editor) => editor.can().undo() },
    redo: { run: (chain) => chain.redo(), canRun: (editor) => editor.can().redo() },
    bold: { run: (chain) => chain.toggleBold(), isActive: (editor) => editor.isActive("bold") },
    italic: { run: (chain) => chain.toggleItalic(), isActive: (editor) => editor.isActive("italic") },
    underline: { run: (chain) => chain.toggleUnderline(), isActive: (editor) => editor.isActive("underline") },
    strike: { run: (chain) => chain.toggleStrike(), isActive: (editor) => editor.isActive("strike") },
    code: { run: (chain) => chain.toggleCode(), isActive: (editor) => editor.isActive("code") },
    textColor: color("textColor"),
    removeTextColor: { run: (chain) => chain.unsetMark("textColor") },
    highlight: color("highlight"),
    removeHighlight: { run: (chain) => chain.unsetMark("highlight") },
    bulletList: { run: (chain) => chain.toggleBulletList(), isActive: (editor) => editor.isActive("bulletList") },
    orderedList: { run: (chain) => chain.toggleOrderedList(), isActive: (editor) => editor.isActive("orderedList") },
    blockquote: { run: (chain) => chain.toggleBlockquote(), isActive: (editor) => editor.isActive("blockquote") },
    codeBlock: { run: (chain) => chain.toggleCodeBlock(), isActive: (editor) => editor.isActive("codeBlock") },
    insertTable: {
        run: (chain) => chain.insertTable(newTable),
        canRun: (editor) => !isInTable(editor),
    },
    addRowAbove: { run: (chain) => chain.addRowBefore(), canRun: isInTable },
    addRow: { run: (chain) => chain.addRowAfter(), canRun: isInTable },
    addColumnLeft: { run: (chain) => chain.addColumnBefore(), canRun: isInTable },
    addColumn: { run: (chain) => chain.addColumnAfter(), canRun: isInTable },
    deleteRow: { run: (chain) => chain.deleteRow(), canRun: isInTable },
    deleteColumn: { run: (chain) => chain.deleteColumn(), canRun: isInTable },
    deleteTable: { run: (chain) => chain.deleteTable(), canRun: isInTable },
    info: callout("info"),
    tip: callout("tip"),
    warning: callout("warning"),
    danger: callout("danger"),
    removeCallout: { run: (chain) => chain.lift("callout"), canRun: (editor) => editor.isActive("callout") },
};

function color(mark) {
    return {
        run: (chain, editor, color) => chain.toggleMark(mark, { color }),
        isActive: (editor, color) => editor.isActive(mark, { color }),
    };
}

function callout(kind) {
    return {
        run: (chain, editor) => editor.isActive("callout")
            ? chain.updateAttributes("callout", { kind })
            : chain.wrapIn("callout", { kind }),
        isActive: (editor) => editor.isActive("callout", { kind }),
    };
}

function start(field) {
    const textarea = field.querySelector("textarea");
    const buttons = field.querySelectorAll("[data-command]");
    const textStyle = field.querySelector("[data-text-style]");

    const editor = new Editor({
        element: field.querySelector(".editor-content"),
        content: textarea.value,
        injectCSS: false, // Our security policy blocks it. The styles are in components.css.
        extensions: [
            StarterKit.configure({
                heading: false,
                link: { openOnClick: false, HTMLAttributes: { target: null, rel: null } },
            }),
            Heading,
            Tables,
            Callout,
            Highlight, // Around the colored text, so the text keeps its color.
            TextColor,
            Picture,
            Placeholder.configure({ placeholder: field.dataset.placeholder }),
        ],
        editorProps: {
            attributes: { role: "textbox", "aria-multiline": "true", "aria-labelledby": "editor-label" },
            transformPastedHTML: shiftHeadings,
            ...createPictureEvents(field, () => editor),
        },
        onTransaction: ({ editor }) => showState(editor),
    });

    // The editor adds an empty line after a table, but only at the first click. Doing that now, before listening
    // for changes, keeps it from looking like something the person wrote.
    editor.view.dispatch(editor.state.tr);
    editor.on("update", () => {
        textarea.value = editor.isEmpty ? "" : editor.getHTML();
        textarea.dispatchEvent(new Event("input", { bubbles: true }));
    });

    function showState(editor) {
        for (const button of buttons) {
            const { isActive, canRun } = tools[button.dataset.command];
            if (isActive) {
                button.setAttribute("aria-pressed", isActive(editor, button.dataset.color));
            }
            if (canRun) {
                button.disabled = !canRun(editor);
            }
        }
        for (const summary of field.querySelectorAll("[data-shows]")) {
            const { color } = editor.getAttributes(summary.dataset.shows);
            summary.toggleAttribute("data-color", Boolean(color));
            if (color) {
                summary.dataset.color = color;
            }
        }
        textStyle.value = editor.getAttributes("heading").level ?? "";
    }

    for (const button of buttons) {
        button.addEventListener("click", () => {
            button.closest("details")?.removeAttribute("open");
            tools[button.dataset.command].run(editor.chain().focus(), editor, button.dataset.color).run();
        });
    }

    textStyle.addEventListener("change", () => {
        const level = Number(textStyle.value);
        const chain = editor.chain().focus();
        (level ? chain.setHeading({ level }) : chain.setParagraph()).run();
    });

    startLinks(field, editor);
    startPictures(field, editor);
    startContents(field, editor);
    startFullScreen(field);
    startHelp(field, editor);
    showState(editor);

    field.querySelector(".editor-tools").inert = false;
    field.querySelector(".loading").hidden = true;
    field.querySelector("[data-editor-failed]").hidden = true;
    field.classList.add("is-ready");
}

function startLinks(field, editor) {
    const button = field.querySelector("[data-link]");
    const dialog = field.querySelector("[data-link-dialog]");
    const input = dialog.querySelector("input");

    button.addEventListener("click", () => {
        input.value = editor.getAttributes("link").href ?? "";
        dialog.querySelector("[data-link-remove]").hidden = !editor.isActive("link");
        dialog.showModal();
        input.select();
    });
    editor.on("transaction", () => button.setAttribute("aria-pressed", editor.isActive("link")));

    const save = () => {
        dialog.close();
        const href = toAddress(input.value.trim());
        if (href) {
            setLink(editor, href);
        }
    };
    dialog.querySelector("[data-link-save]").addEventListener("click", save);
    dialog.querySelector("[data-link-cancel]").addEventListener("click", () => dialog.close());
    dialog.querySelector("[data-link-remove]").addEventListener("click", () => {
        dialog.close();
        editor.chain().focus().extendMarkRange("link").unsetLink().run();
    });
    input.addEventListener("keydown", (event) => {
        if (event.key === "Enter") {
            event.preventDefault(); // Otherwise it saves the whole page.
            save();
        }
    });
}

// With no text selected, the address itself becomes the text.
function setLink(editor, href) {
    const chain = editor.chain().focus();
    if (editor.state.selection.empty && !editor.isActive("link")) {
        chain.insertContent({ type: "text", text: href, marks: [{ type: "link", attrs: { href } }] }).run();
    } else {
        chain.extendMarkRange("link").setLink({ href }).run();
    }
}

// People type "example.com". Without https:// it would point to a page inside the wiki.
function toAddress(text) {
    return text === "" || /^(https?:|mailto:|\/|#)/i.test(text) ? text : `https://${text}`;
}

// The headings as they are now, each time the menu opens.
function startContents(field, editor) {
    const menu = field.querySelector("[data-contents]");
    const list = menu.querySelector(".menu-items");
    menu.addEventListener("toggle", () => {
        if (!menu.open) {
            return;
        }

        const items = [];
        editor.state.doc.descendants((node, position) => {
            if (node.type.name === "heading" && node.textContent.trim() !== "") {
                const item = document.createElement("button");
                item.type = "button";
                item.className = `menu-item contents-${node.attrs.level - 1}`;
                item.textContent = node.textContent;
                item.addEventListener("click", () => {
                    menu.open = false;
                    editor.chain().setTextSelection(position + 1).focus(null, { scrollIntoView: false }).run();
                    editor.view.nodeDOM(position).scrollIntoView({ block: "start" });
                });
                items.push(item);
            }
        });
        list.replaceChildren(...items);
        if (items.length === 0) {
            const note = document.createElement("p");
            note.textContent = menu.dataset.empty;
            list.append(note);
        }
    });
}

function startFullScreen(field) {
    const button = field.querySelector("[data-full-screen]");
    const area = field.closest("form") ?? field;
    button.addEventListener("click", () => {
        button.setAttribute("aria-pressed", area.classList.toggle("is-full-screen"));
    });
}

function startHelp(field, editor) {
    const dialog = field.querySelector("[data-help-dialog]");
    field.querySelector("[data-help]").addEventListener("click", () => dialog.showModal());
    dialog.querySelector("[data-help-close]").addEventListener("click", () => dialog.close());
    dialog.addEventListener("close", () => editor.commands.focus());

    if (/Mac|iPhone|iPad/.test(navigator.platform)) {
        for (const key of dialog.querySelectorAll("kbd")) {
            key.textContent = key.textContent.replace("Ctrl", "⌘").replace("Alt", "⌥");
        }
    }
}

document.querySelectorAll("[data-editor]").forEach(start);
