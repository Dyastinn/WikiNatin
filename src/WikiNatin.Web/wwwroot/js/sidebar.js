// Scrolls a long tree to the open page. On small screens the sidebar only gets its size when it is opened.
const sidebar = document.querySelector(".sidebar");

function showCurrent() {
    const current = sidebar.querySelector("[aria-current]");
    if (current) {
        const distance = current.getBoundingClientRect().bottom - sidebar.getBoundingClientRect().bottom;
        if (distance > 0) {
            sidebar.scrollTop += distance + sidebar.clientHeight / 2;
        }
    }
}

showCurrent();
sidebar.addEventListener("toggle", showCurrent);
