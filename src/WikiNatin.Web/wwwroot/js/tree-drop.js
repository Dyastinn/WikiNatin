// While arranging, a page or section can be dropped on a section in the sidebar, or on the name of the space.
// It comes from a row of the list (reorder.js) or from the sidebar itself. Without a mouse, people use
// "Move to…" in the menu of a row, which opens a page that sends the same form.
const sidebar = document.querySelector(".sidebar");
const edge = 40; // This close to the top or bottom of the sidebar, it scrolls along.
const openAfter = 700; // Milliseconds above a closed section before it opens.
let target = null;
let label = null;
let timer;

// What the pointer is on: the link of a section or of the space, but nothing inside the dragged item itself.
// data-fixed="true" marks what the person can't manage. That can't be moved, and nothing can be moved into it.
function findTarget(element, id) {
    const link = element?.closest(".tree-link");
    const section = link?.nextElementSibling?.dataset.section;
    const canDrop = link && link.dataset.fixed !== "true" && (section || link.matches(".tree-space"));
    return canDrop && section !== id && !link.closest(`details[data-section="${id}"]`) ? link : null;
}

function setTarget(link) {
    if (link === target) {
        return;
    }
    clearTimeout(timer);
    target?.classList.remove("is-target");
    target = link;
    target?.classList.add("is-target");
    const inside = link?.nextElementSibling;
    if (inside?.matches("details:not([open])")) {
        timer = setTimeout(() => inside.open = true, openAfter);
    }
}

// Call this for every frame of dragging. True when the pointer is above the sidebar.
export function dragOverTree({ id, title, x, y }) {
    const element = document.elementFromPoint(x, y);
    const isOver = sidebar.contains(element);
    setTarget(isOver ? findTarget(element, id) : null);
    if (!isOver) {
        label?.remove();
        label = null;
        return false;
    }

    const view = sidebar.getBoundingClientRect();
    if (y < view.top + edge) {
        sidebar.scrollBy(0, -6);
    } else if (y > view.bottom - edge) {
        sidebar.scrollBy(0, 6);
    }

    if (!label) {
        label = document.createElement("div");
        label.className = "drag-label";
        label.textContent = title;
        document.body.append(label);
    }
    label.style.translate = `${x + 12}px ${y + 12}px`;
    return true;
}

// Call this when dragging ends.
export function endOverTree(id, isDropped) {
    const link = target;
    setTarget(null);
    label?.remove();
    label = null;
    if (link && isDropped) {
        move(id, link.nextElementSibling?.dataset.section ?? "");
    }
}

async function move(id, section) {
    const form = new FormData();
    form.set("to", section);
    form.set("__RequestVerificationToken", document.querySelector("#contents [name=__RequestVerificationToken]").value);
    // The answer goes to another page. Stay here instead, and show this one again with the saved message.
    const response = await fetch(`/sections/move/${id}`, { method: "POST", body: form, redirect: "manual" }).catch(() => null);
    if (response?.type === "opaqueredirect") {
        htmx.ajax("GET", location.href, { source: "#contents", target: "#contents", swap: "outerHTML" });
    } else if (response?.ok) {
        location.href = `/sections/move/${id}?arrange=true${section && `&to=${section}`}`; // Someone would gain or lose access. Ask first.
    } else {
        location.reload(); // Someone else changed it in the meantime.
    }
}

// Dragging something that is in the sidebar. Only with a mouse: a finger scrolls the sidebar.
let drag = null;

function follow() {
    if (drag?.isMoving) {
        dragOverTree(drag);
        requestAnimationFrame(follow);
    }
}

function stop(isDropped) {
    const { id, isMoving } = drag;
    drag = null;
    if (!isMoving) {
        return;
    }
    endOverTree(id, isDropped);
    // Letting go also counts as a click, which would open the link.
    const ignore = (event) => event.preventDefault();
    sidebar.addEventListener("click", ignore, true);
    setTimeout(() => sidebar.removeEventListener("click", ignore, true));
}

sidebar.addEventListener("dragstart", (event) => event.preventDefault());
sidebar.addEventListener("pointerdown", (event) => {
    const link = event.target.closest(".tree-link");
    const id = link?.parentElement.dataset.node;
    if (id && link.dataset.fixed !== "true" && event.pointerType === "mouse" && event.button === 0) {
        drag = { link, id, title: link.textContent, x: event.clientX, y: event.clientY, isMoving: false };
    }
});
document.addEventListener("pointermove", (event) => {
    if (!drag) {
        return;
    }
    const isFar = Math.hypot(event.clientX - drag.x, event.clientY - drag.y) > 5;
    if (drag.isMoving || isFar) {
        drag.x = event.clientX;
        drag.y = event.clientY;
    }
    if (!drag.isMoving && isFar) {
        drag.isMoving = true;
        drag.link.setPointerCapture(event.pointerId);
        requestAnimationFrame(follow);
    }
});
document.addEventListener("pointerup", (event) => {
    if (drag) {
        if (drag.isMoving) {
            dragOverTree({ ...drag, x: event.clientX, y: event.clientY });
        }
        stop(true);
    }
});
document.addEventListener("pointercancel", () => drag && stop(false));
document.addEventListener("keydown", (event) => {
    if (drag && event.key === "Escape") {
        stop(false);
    }
});
