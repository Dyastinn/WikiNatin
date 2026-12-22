import { Editor, StarterKit } from "../lib/tiptap/tiptap.js";

// What each toolbar button does, and when it is shown as pressed.
const tools = {
    bold: { run: (chain) => chain.toggleBold(), isActive: (editor) => editor.isActive("bold") },
    italic: { run: (chain) => chain.toggleItalic(), isActive: (editor) => editor.isActive("italic") },
    heading2: {
        run: (chain) => chain.toggleHeading({ level: 2 }),
        isActive: (editor) => editor.isActive("heading", { level: 2 }),
    },
    heading3: {
        run: (chain) => chain.toggleHeading({ level: 3 }),
        isActive: (editor) => editor.isActive("heading", { level: 3 }),
    },
    bulletList: { run: (chain) => chain.toggleBulletList(), isActive: (editor) => editor.isActive("bulletList") },
    orderedList: { run: (chain) => chain.toggleOrderedList(), isActive: (editor) => editor.isActive("orderedList") },
    blockquote: { run: (chain) => chain.toggleBlockquote(), isActive: (editor) => editor.isActive("blockquote") },
    codeBlock: { run: (chain) => chain.toggleCodeBlock(), isActive: (editor) => editor.isActive("codeBlock") },
    link: { run: askForLink, isActive: (editor) => editor.isActive("link") },
    undo: { run: (chain) => chain.undo() },
    redo: { run: (chain) => chain.redo() },
};

// An empty address removes the link. With no text selected, the address itself becomes the text.
function askForLink(chain, editor, question) {
    const answer = window.prompt(question, editor.getAttributes("link").href ?? "");
    if (answer === null) {
        return chain;
    }

    const href = toAddress(answer.trim());
    if (href && editor.state.selection.empty && !editor.isActive("link")) {
        return chain.insertContent({ type: "text", text: href, marks: [{ type: "link", attrs: { href } }] });
    }

    chain = chain.extendMarkRange("link");
    return href ? chain.setLink({ href }) : chain.unsetLink();
}

// People type "example.com". Without https:// it would point to a page inside the wiki.
function toAddress(text) {
    return text === "" || /^(https?:|mailto:|\/|#)/i.test(text) ? text : `https://${text}`;
}

function start(field) {
    const textarea = field.querySelector("textarea");
    const buttons = field.querySelectorAll("[data-command]");

    const editor = new Editor({
        element: field.querySelector(".editor-content"),
        content: textarea.value,
        injectCSS: false, // Our security policy blocks it. The styles are in components.css.
        extensions: [
            StarterKit.configure({
                heading: { levels: [2, 3, 4] },
                link: { openOnClick: false, HTMLAttributes: { target: null, rel: null } },
            }),
        ],
        editorProps: {
            attributes: { role: "textbox", "aria-multiline": "true", "aria-labelledby": "editor-label" },
        },
        onUpdate: () => {
            textarea.value = editor.isEmpty ? "" : editor.getHTML();
        },
        onTransaction: ({ editor }) => {
            for (const button of buttons) {
                const isActive = tools[button.dataset.command].isActive;
                if (isActive) {
                    button.setAttribute("aria-pressed", isActive(editor));
                }
            }
        },
    });

    for (const button of buttons) {
        button.addEventListener("click", () => {
            const chain = editor.chain().focus();
            tools[button.dataset.command].run(chain, editor, field.dataset.linkQuestion).run();
        });
    }

    field.querySelector(".editor").hidden = false;
    textarea.hidden = true;
}

document.querySelectorAll("[data-editor]").forEach(start);
