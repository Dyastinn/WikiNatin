// Runs before editor.js, to say so when the editor can't be downloaded or doesn't start.
// Otherwise people would wait forever.
window.addEventListener("error", (event) => {
    if (event.target !== window && !event.target.matches("[data-editor-script]")) {
        return;
    }
    for (const field of document.querySelectorAll("[data-editor]:not(.is-ready)")) {
        field.querySelector(".loading").hidden = true;
        field.querySelector("[data-editor-failed]").hidden = false;
    }
}, true);
