// Protects the text on the New page and Edit page forms.
const form = document.querySelector("[data-page-form]");
const note = form.querySelector("[data-unsaved-note]");
let isSending = false;

function setUnsaved(isUnsaved) {
    note.hidden = !isUnsaved;
}

// Only fields that are saved have a name.
form.addEventListener("input", (event) => {
    if (event.target.name) {
        setUnsaved(true);
    }
});

form.addEventListener("submit", (event) => {
    // A double click would save twice, and the second save would look like someone else's.
    if (isSending) {
        event.preventDefault();
    }
    isSending = true;
});

// The browser may show this same form again when someone goes back.
window.addEventListener("pageshow", () => {
    isSending = false;
});

window.addEventListener("beforeunload", (event) => {
    if (!note.hidden && !isSending) {
        event.preventDefault();
    }
});

document.addEventListener("keydown", (event) => {
    // With Shift, the same keys strike text through.
    if ((event.ctrlKey || event.metaKey) && !event.shiftKey && event.key.toLowerCase() === "s") {
        event.preventDefault();
        form.requestSubmit();
    }
});
