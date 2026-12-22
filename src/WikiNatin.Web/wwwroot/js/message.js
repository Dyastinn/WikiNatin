// The X on the message that something was saved. Without a click, the message goes away by itself (components.css).
for (const message of document.querySelectorAll(".message")) {
    message.querySelector(".message-close").addEventListener("click", () => message.remove());
}
