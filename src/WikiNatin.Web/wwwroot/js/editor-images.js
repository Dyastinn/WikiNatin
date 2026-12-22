// Pictures in the editor: from the button, pasted or dropped. Each is uploaded at once, and the text has only its address.
import { Node } from "../lib/tiptap/tiptap.js";

const types = ["image/png", "image/jpeg", "image/gif", "image/webp"];

// The address of one of our files, or null. A picture copied from a page of this wiki has the full address.
function toFileAddress(text) {
    if (!URL.canParse(text ?? "", location.href)) {
        return null;
    }
    const url = new URL(text ?? "", location.href);
    return url.origin === location.origin && /^\/files\/[1-9]\d*$/.test(url.pathname) ? url.pathname : null;
}

// How wide a picture is, in percent of the text around it, so it looks the same on every screen. Null is its own size.
const smallest = 5;
function toPercent(text) {
    const percent = /^\d{1,3}%$/.test(text ?? "") ? parseInt(text, 10) : 0;
    return percent >= smallest && percent <= 100 ? `${percent}%` : null;
}

// Pictures of other websites are left out. The server removes them too.
export const Picture = Node.create({
    name: "picture",
    group: "block",
    atom: true,
    draggable: true,
    addAttributes: () => ({
        src: { default: null, parseHTML: (element) => toFileAddress(element.getAttribute("src")) },
        alt: { default: "" },
        width: { default: null, parseHTML: (element) => toPercent(element.getAttribute("width")) },
    }),
    parseHTML: () => [{ tag: "img[src]", getAttrs: (element) => toFileAddress(element.getAttribute("src")) ? null : false }],
    renderHTML: ({ HTMLAttributes }) => ["img", HTMLAttributes],
    addNodeView: () => showPicture,
});

// A picture in the editor, with a corner to drag. The window behind the picture button does the same without a mouse.
function showPicture({ node, view, getPos }) {
    const dom = document.createElement("div");
    const image = document.createElement("img");
    const corner = document.createElement("span");
    dom.className = "picture";
    corner.className = "picture-corner";
    corner.setAttribute("aria-hidden", "true");
    dom.append(image, corner);

    const update = (newNode) => {
        if (newNode.type !== node.type) {
            return false;
        }
        node = newNode;
        if (image.getAttribute("src") !== node.attrs.src) {
            image.src = node.attrs.src;
        }
        image.alt = node.attrs.alt;
        dom.style.width = node.attrs.width ?? "";
        return true;
    };
    update(node);

    corner.addEventListener("mousedown", (event) => event.preventDefault()); // Otherwise it drags the picture away.
    corner.addEventListener("pointerdown", (event) => {
        if (!event.isPrimary || event.button !== 0) {
            return;
        }
        corner.setPointerCapture(event.pointerId);
        const startWidth = dom.getBoundingClientRect().width;
        const style = getComputedStyle(dom.parentElement);
        const fullWidth = dom.parentElement.clientWidth - parseFloat(style.paddingLeft) - parseFloat(style.paddingRight);
        const controller = new AbortController();
        const { signal } = controller;
        let width = node.attrs.width;

        corner.addEventListener("pointermove", (move) => {
            const percent = Math.round((startWidth + move.clientX - event.clientX) / fullWidth * 100);
            width = `${Math.min(100, Math.max(smallest, percent))}%`;
            dom.style.width = width;
        }, { signal });
        corner.addEventListener("pointercancel", () => {
            controller.abort();
            update(node);
        }, { signal });
        corner.addEventListener("pointerup", () => {
            controller.abort();
            if (width !== node.attrs.width) {
                view.dispatch(view.state.tr.setNodeAttribute(getPos(), "width", width)); // One step for undo.
            }
        }, { signal });
    });

    return {
        dom,
        update,
        stopEvent: (event) => event.target === corner,
        ignoreMutation: () => true,
    };
}

// Returns what the editor calls when something is pasted or dropped. getEditor, because it doesn't exist yet by then.
export function createPictureEvents(field, getEditor) {
    return {
        handlePaste: (view, event) => {
            const files = [...event.clipboardData.files];
            // Word and Excel add a picture of the text. The text is what people want. A picture of this wiki is already uploaded.
            if (!files.length || hasTextOrOwnPicture(event.clipboardData)) {
                return false;
            }
            upload(field, getEditor(), files, view.state.selection.to);
            return true;
        },
        handleDrop: (view, event, slice, isMoved) => {
            const files = [...event.dataTransfer?.files ?? []];
            if (isMoved || !files.length || hasTextOrOwnPicture(event.dataTransfer)) {
                return false;
            }
            event.preventDefault(); // Otherwise the browser opens the file and leaves the page.
            const place = view.posAtCoords({ left: event.clientX, top: event.clientY });
            upload(field, getEditor(), files, place?.pos ?? view.state.selection.to);
            return true;
        },
    };
}

function hasTextOrOwnPicture(data) {
    const html = new DOMParser().parseFromString(data.getData("text/html"), "text/html");
    return html.body.textContent.trim() !== "" || [...html.querySelectorAll("img")].some((image) => toFileAddress(image.getAttribute("src")));
}

const uploads = new Set();

async function upload(field, editor, files, position) {
    const note = field.querySelector("[data-image-note]");
    const pictures = files.filter((file) => types.includes(file.type));
    if (!pictures.length) {
        showNote(note, note.dataset.notAPicture, true);
        return;
    }

    // People can write on meanwhile, so the place moves along with the text.
    const follow = ({ transaction }) => position = transaction.mapping.map(position);
    editor.on("transaction", follow);
    let error = null;
    const work = (async () => {
        const addresses = [];
        showNote(note, note.dataset.uploading, false);
        for (const picture of pictures) {
            const result = await send(field.closest("form"), picture);
            if (result?.url) {
                addresses.push(result.url);
            } else {
                error = result?.error ?? note.dataset.failed;
            }
        }
        if (addresses.length) {
            insert(editor, position, addresses);
        }
        return !error;
    })();
    uploads.add(work);
    await work;
    uploads.delete(work);
    editor.off("transaction", follow);
    if (error) {
        showNote(note, error, true);
    } else if (!uploads.size && !note.classList.contains("is-error")) {
        note.hidden = true;
    }
}

function insert(editor, position, addresses) {
    const isWaiting = editor.state.selection.to === position; // Not writing somewhere else meanwhile.
    const pictures = addresses.map((src) => ({ type: "picture", attrs: { src } }));
    editor.commands.insertContentAt(position, pictures, { updateSelection: false });
    if (!isWaiting) {
        return;
    }

    // Puts the cursor in the line after the last one. A picture that stays selected is replaced by what someone types next.
    let end = 0;
    editor.state.doc.descendants((node, start) => {
        if (node.attrs.src === addresses.at(-1)) {
            end = start + node.nodeSize;
        }
    });
    const chain = editor.chain();
    if (!editor.state.doc.resolve(end).nodeAfter?.isTextblock) {
        chain.insertContentAt(end, { type: "paragraph" }, { updateSelection: false });
    }
    chain.setTextSelection(end + 1).run();
}

// The address, an error to show, or null when there was no real answer.
async function send(form, picture) {
    const data = new FormData();
    data.append("Upload", picture, picture.name);
    data.append("__RequestVerificationToken", form.elements.__RequestVerificationToken.value);
    try {
        const response = await fetch(form.dataset.imageUrl, { method: "POST", body: data, redirect: "error" });
        return await response.json();
    } catch {
        return null;
    }
}

function showNote(note, text, isError) {
    note.textContent = text;
    note.classList.toggle("is-error", isError);
    note.hidden = false;
}

export function startPictures(field, editor) {
    const button = field.querySelector("[data-image]");
    const input = field.querySelector("[data-image-files]");
    const dialog = field.querySelector("[data-image-dialog]");
    const description = dialog.querySelector("input");
    const size = dialog.querySelector("select");
    const customSize = size.querySelector("[data-custom]");
    const form = field.closest("form");
    if (!form?.dataset.imageUrl) {
        button.disabled = true; // On the styleguide there is no page to add one to.
        return;
    }

    // A text that starts with a picture opens with it selected. Nobody chose it, so the cursor goes to the last line.
    if (editor.isActive("picture")) {
        editor.commands.setTextSelection(editor.state.doc.content.size);
    }

    const openDialog = () => {
        const { alt, width } = editor.getAttributes("picture");
        description.value = alt ?? "";
        size.value = width ?? "";
        customSize.hidden = size.selectedIndex >= 0;
        if (!customSize.hidden) {
            customSize.value = customSize.textContent = width; // From dragging the corner.
            size.value = width;
        }
        dialog.showModal();
    };

    // On a picture, the button is for its size and description. So is a double click.
    editor.view.dom.addEventListener("dblclick", (event) => {
        if (event.target.closest(".picture") && editor.isActive("picture")) {
            openDialog();
        }
    });
    button.addEventListener("click", () => {
        if (editor.isActive("picture")) {
            openDialog();
        } else {
            input.click();
        }
    });
    editor.on("transaction", () => button.setAttribute("aria-pressed", editor.isActive("picture")));
    input.addEventListener("change", () => {
        upload(field, editor, [...input.files], editor.state.selection.to);
        input.value = ""; // So the same file can be chosen again.
    });

    const save = () => {
        dialog.close();
        editor.chain().focus().updateAttributes("picture", { alt: description.value.trim(), width: size.value || null }).run();
    };
    dialog.querySelector("[data-image-save]").addEventListener("click", save);
    dialog.querySelector("[data-image-cancel]").addEventListener("click", () => dialog.close());
    dialog.querySelector("[data-image-remove]").addEventListener("click", () => {
        dialog.close();
        editor.chain().focus().deleteSelection().run();
    });
    description.addEventListener("keydown", (event) => {
        if (event.key === "Enter") {
            event.preventDefault(); // Otherwise it saves the whole page.
            save();
        }
    });

    // Saving waits for pictures that are on their way. When one fails, the person sees why first.
    form.addEventListener("submit", async (event) => {
        if (!uploads.size) {
            return;
        }
        event.preventDefault();
        event.stopImmediatePropagation(); // Before page-form.js thinks it is being sent.
        const results = await Promise.all(uploads);
        if (results.every(Boolean)) {
            form.requestSubmit(event.submitter);
        }
    }, true);
}
