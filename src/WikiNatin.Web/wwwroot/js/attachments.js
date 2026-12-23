// Attachments beside the form of a page (_FileChoices.cshtml). A file is uploaded at once, and saving the page attaches it.
const form = document.getElementById("page-form");
const button = document.querySelector("[data-attach]");
const input = document.querySelector("[data-attach-files]");
const note = document.querySelector("[data-attach-note]");
const section = document.querySelector("[data-attachments]");
const list = section.querySelector("ul");
let uploading = null;

button.addEventListener("click", () => input.click());
input.addEventListener("change", () => {
    const files = [...input.files];
    input.value = ""; // So the same file can be chosen again.
    uploading = upload(files);
});

list.addEventListener("click", (event) => {
    const remove = event.target.closest("[data-remove-new]");
    if (remove) {
        remove.closest("li").remove();
        section.hidden = !list.children.length;
        button.focus();
        saveDraft();
    }
});

// False when a file was refused.
async function upload(files) {
    button.disabled = true;
    showNote(note.dataset.uploading, false);
    const errors = [];
    for (const file of files) {
        const result = file.size > Number(form.dataset.maxBytes) ? { error: form.dataset.tooBig } : await send(file);
        if (result?.url) {
            addRow(result);
        } else {
            errors.push(`${file.name}: ${result?.error ?? note.dataset.failed}`);
        }
    }
    button.disabled = false;
    uploading = null;
    note.hidden = !errors.length;
    if (errors.length) {
        showNote(errors.join("\n"), true);
    }
    return !errors.length;
}

// The address and name, an error to show, or null when there was no real answer.
async function send(file) {
    const data = new FormData();
    data.append("Upload", file, file.name);
    data.append("__RequestVerificationToken", form.elements.__RequestVerificationToken.value);
    try {
        const response = await fetch(form.dataset.fileUrl, { method: "POST", body: data, redirect: "error" });
        return await response.json();
    } catch {
        return null;
    }
}

function addRow({ id, url, name }) {
    const row = section.querySelector("template").content.firstElementChild.cloneNode(true);
    const link = row.querySelector("a");
    link.href = url;
    link.textContent = link.title = name;
    row.querySelector("input").value = id;
    const remove = row.querySelector("button");
    remove.title = remove.title.replace("{0}", () => name);
    remove.setAttribute("aria-label", remove.title);
    list.append(row);
    section.hidden = false;
    saveDraft();
}

function showNote(text, isError) {
    note.textContent = text;
    note.classList.toggle("field-error", isError);
    note.hidden = false;
}

// See page-form.js.
function saveDraft() {
    form.dispatchEvent(new Event("change-attachments"));
}

// Saving waits for files that are on their way. When one is refused, the person sees why first.
form.addEventListener("submit", async (event) => {
    if (!uploading) {
        return;
    }
    event.preventDefault();
    event.stopImmediatePropagation(); // Before page-form.js thinks it is being sent.
    if (await uploading) {
        form.requestSubmit(event.submitter);
    }
}, true);
