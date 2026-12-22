// The X on the message that something was saved. Without a click, the message goes away by itself (components.css).
document.addEventListener("click", (event) => {
    if (event.target.closest(".message-close")) {
        event.target.closest(".message").remove();
    }
});
