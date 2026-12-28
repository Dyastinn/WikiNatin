// Keeps the tree the way it was when another page opens: the same sections open, scrolled to the same place.
const sidebar = document.querySelector(".sidebar");
const scrollKey = "sidebar-scroll";
const limit = 50; // The same as in OpenSections.cs.

// The server reads this cookie and sends the tree with these sections open.
function remember(sections, isOpen) {
    const cookie = document.cookie.split("; ").find((item) => item.startsWith("open-sections="));
    const ids = new Set(cookie?.split("=")[1].split(".").filter(Boolean));
    for (const { dataset } of sections) {
        ids.delete(dataset.section);
        if (isOpen) {
            ids.add(dataset.section); // At the end, so the oldest are dropped first.
        }
    }
    document.cookie = `open-sections=${[...ids].slice(-limit).join(".")}; path=/; samesite=lax${location.protocol === "https:" ? "; secure" : ""}`;
}

// Closing a section also closes what is in it.
sidebar.addEventListener("toggle", ({ target }) => {
    if (target.matches("details")) {
        remember(target.open ? [target] : [target, ...target.querySelectorAll("details")], target.open);
    }
}, true);
remember(sidebar.querySelectorAll("details[open]"), true);

function showCurrent() {
    const current = sidebar.querySelector("[aria-current]")?.getBoundingClientRect();
    const view = sidebar.getBoundingClientRect();
    if (current && (current.top < view.top || current.bottom > view.bottom)) {
        sidebar.scrollTop += current.top - view.top - view.height / 2;
    }
}

// On small screens the sidebar only gets its size when it is opened.
function restoreScroll() {
    sidebar.scrollTop = sessionStorage.getItem(scrollKey) ?? 0;
    showCurrent();
}

restoreScroll();
sidebar.addEventListener("toggle", (event) => {
    if (event.target === sidebar && event.newState === "open") {
        restoreScroll();
    }
});
sidebar.addEventListener("scroll", () => sessionStorage.setItem(scrollKey, sidebar.scrollTop));
