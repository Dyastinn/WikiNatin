// Says at once that a file is too big, instead of after sending all of it (Attach.cshtml). The server checks it again.
const form = document.querySelector("[data-upload]");
const input = form.querySelector("[type=file]");
const error = form.querySelector(".field-error");
const isTooBig = () => input.files[0]?.size > Number(form.dataset.maxBytes);

input.addEventListener("change", () => {
    error.textContent = isTooBig() ? error.dataset.tooBig : "";
});
form.addEventListener("submit", (event) => {
    if (isTooBig()) {
        event.preventDefault();
        input.focus();
    } else {
        form.querySelector("button").disabled = true; // Sending can take a while. One time is enough.
    }
});
// The browser can show this page again after going back.
window.addEventListener("pageshow", () => form.querySelector("button").disabled = false);
