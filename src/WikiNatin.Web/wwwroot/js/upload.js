// Says at once that a file is too big, instead of after sending all of it (Attach.cshtml, _PictureField.cshtml).
// The server checks it again.
for (const input of document.querySelectorAll("[data-max-bytes]")) {
    const error = input.closest(".field").querySelector(".field-error");
    const isTooBig = () => input.files[0]?.size > Number(input.dataset.maxBytes);

    input.addEventListener("change", () => {
        error.textContent = isTooBig() ? error.dataset.tooBig : "";
    });
    input.form?.addEventListener("submit", (event) => {
        if (isTooBig()) {
            event.preventDefault();
            input.focus();
        } else {
            input.form.querySelector("button").disabled = true; // Sending can take a while. One time is enough.
        }
    });
    // The browser can show this page again after going back.
    window.addEventListener("pageshow", () => {
        if (input.form) {
            input.form.querySelector("button").disabled = false;
        }
    });
}
