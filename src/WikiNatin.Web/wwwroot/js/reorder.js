// Changes the order of a list by dragging a row by its grip, or with the arrow keys on the grip.
// The server saves it, and htmx shows the list again (_ChildrenList.cshtml).
import "./menu.js";

const edge = 80; // This close to the top or bottom of the window, the page scrolls along.
let drag = null;

function send(row, to, neighbor) {
    const form = row.querySelector("form");
    form.elements.NeighborId.value = neighbor?.dataset.item ?? "";
    form.querySelector(`[value="${to}"]`).click(); // htmx only sends the value of a button that was clicked.
}

// Moves the rows around the dragged one, never the dragged one itself: the browser would let go of it.
function place() {
    const { row, y } = drag;
    const middle = (other) => other.getBoundingClientRect().top + other.offsetHeight / 2;
    while (row.previousElementSibling && y < middle(row.previousElementSibling)) {
        row.after(row.previousElementSibling);
    }
    while (row.nextElementSibling && y > middle(row.nextElementSibling)) {
        row.before(row.nextElementSibling);
    }
}

function follow() {
    if (!drag) {
        return;
    }
    if (drag.y < edge) {
        scrollBy(0, -8);
    } else if (drag.y > innerHeight - edge) {
        scrollBy(0, 8);
    }
    place();
    requestAnimationFrame(follow);
}

function stop(isDropped) {
    const { row, before } = drag;
    drag = null;
    row.classList.remove("is-dragged");
    if (row.nextElementSibling === before) {
        return;
    }
    if (!isDropped) {
        row.parentElement.insertBefore(row, before);
    } else if (row.previousElementSibling) {
        send(row, "Below", row.previousElementSibling);
    } else {
        send(row, "Above", row.nextElementSibling);
    }
}

document.addEventListener("pointerdown", (event) => {
    const grip = event.target.closest("[data-grip]");
    if (grip && event.button === 0 && !drag) {
        const row = grip.closest("li");
        grip.setPointerCapture(event.pointerId);
        row.classList.add("is-dragged");
        drag = { row, before: row.nextElementSibling, y: event.clientY, pointer: event.pointerId };
        requestAnimationFrame(follow);
    }
});
document.addEventListener("pointermove", (event) => {
    if (drag?.pointer === event.pointerId) {
        drag.y = event.clientY;
    }
});
document.addEventListener("pointerup", (event) => {
    if (drag?.pointer === event.pointerId) {
        drag.y = event.clientY;
        place();
        stop(true);
    }
});
document.addEventListener("pointercancel", (event) => {
    if (drag?.pointer === event.pointerId) {
        stop(false);
    }
});

document.addEventListener("keydown", (event) => {
    if (drag) {
        if (event.key === "Escape") {
            stop(false);
        }
        return;
    }
    const to = { ArrowUp: "Up", ArrowDown: "Down" }[event.key];
    const grip = event.target.closest?.("[data-grip]");
    if (grip && to) {
        event.preventDefault();
        send(grip.closest("li"), to);
    }
});

// When saving fails, for example because someone deleted the item, show the order as it really is.
for (const problem of ["htmx:responseError", "htmx:sendError"]) {
    document.addEventListener(problem, (event) => {
        if (event.target.closest?.("#contents")) {
            location.reload();
        }
    });
}
