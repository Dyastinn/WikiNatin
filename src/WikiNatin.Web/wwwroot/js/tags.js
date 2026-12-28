// Tags beside the form of a page (_TagChoices.cshtml). They are part of the form, so saving the page saves them.
const form = document.getElementById("page-form");
const section = document.querySelector("[data-tags]");
const list = section.querySelector("[data-tag-list]");
const input = section.querySelector("[role=combobox]");
const options = section.querySelector("[role=listbox]");
const addHere = input.placeholder;
const wait = 150;
let timer = null;
let request = null;

input.addEventListener("input", () => {
    clearTimeout(timer);
    if (input.value.includes(",")) {
        input.value.split(",").forEach(add);
        clear();
        return;
    }
    timer = setTimeout(suggest, wait);
});

// Several at once. The box would cut off the list, because it holds only one.
input.addEventListener("paste", (event) => {
    const names = event.clipboardData.getData("text").split(/[,\n]/);
    if (names.length > 1) {
        event.preventDefault();
        names.forEach(add);
        clear();
    }
});

input.addEventListener("keydown", (event) => {
    if (event.isComposing) {
        return; // Enter only ends a word in some languages.
    }
    if (event.key === "Enter") {
        event.preventDefault();
        add(getActive()?.textContent ?? input.value);
        clear();
    } else if (event.key === "Escape" && !options.hidden) {
        event.preventDefault(); // Only the list closes, not the panel around it.
        close();
    } else if ((event.key === "ArrowDown" || event.key === "ArrowUp") && !options.hidden) {
        event.preventDefault();
        move(event.key === "ArrowDown" ? 1 : -1);
    }
});
input.addEventListener("blur", close);

// Before the input loses its focus, which would close the list.
options.addEventListener("pointerdown", (event) => event.preventDefault());
options.addEventListener("click", (event) => {
    const option = event.target.closest("[role=option]");
    if (option) {
        add(option.textContent);
        clear();
    }
});

list.addEventListener("click", (event) => {
    const remove = event.target.closest("[data-remove-tag]");
    if (remove) {
        remove.closest("li").remove();
        showRoom();
        input.focus();
        saveDraft();
    }
});

// What is still in the box is meant as a tag too.
form.addEventListener("submit", () => {
    add(input.value);
    clear();
}, true);

async function suggest() {
    request?.abort();
    request = new AbortController();
    const typed = input.value.trim();
    let names = [];
    if (typed) {
        try {
            const address = `${section.dataset.suggestions}?q=${encodeURIComponent(typed)}`;
            const response = await fetch(address, { signal: request.signal, redirect: "error" });
            names = response.ok ? await response.json() : [];
        } catch (error) {
            if (error.name === "AbortError") {
                return; // Something newer was typed.
            }
        }
    }
    show(names.filter((name) => !has(name)));
}

function show(names) {
    options.replaceChildren(...names.map((name, index) => {
        const option = document.createElement("li");
        option.id = `tag-option-${index}`;
        option.role = "option";
        option.textContent = name;
        option.setAttribute("aria-selected", "false");
        return option;
    }));
    options.hidden = !names.length;
    input.setAttribute("aria-expanded", String(!options.hidden));
    input.removeAttribute("aria-activedescendant");
}

function getActive() {
    return options.querySelector("[aria-selected=true]");
}

function move(step) {
    const all = [...options.children];
    const old = getActive();
    const next = all.at((all.indexOf(old) + step + (old || step > 0 ? 0 : 1)) % all.length);
    old?.setAttribute("aria-selected", "false");
    next.setAttribute("aria-selected", "true");
    next.scrollIntoView({ block: "nearest" });
    input.setAttribute("aria-activedescendant", next.id);
}

function add(text) {
    const name = text.trim().replace(/\s+/g, " ").slice(0, input.maxLength).trim();
    if (!name || has(name) || isFull()) {
        return;
    }
    const tag = section.querySelector("template").content.firstElementChild.cloneNode(true);
    tag.querySelector("span").textContent = tag.querySelector("input").value = name;
    const remove = tag.querySelector("button");
    remove.title = remove.title.replace("{0}", () => name);
    remove.setAttribute("aria-label", remove.title);
    list.append(tag);
    showRoom();
    saveDraft();
}

function has(name) {
    return [...list.querySelectorAll("input")].some((tag) => tag.value.toLowerCase() === name.toLowerCase());
}

function isFull() {
    return list.children.length >= Number(section.dataset.most);
}

function showRoom() {
    input.disabled = isFull();
    input.placeholder = input.disabled ? input.dataset.full : addHere;
}

function clear() {
    clearTimeout(timer);
    input.value = "";
    close();
}

function close() {
    request?.abort();
    show([]);
}

// See page-form.js.
function saveDraft() {
    form.dispatchEvent(new Event("change-beside"));
}

showRoom();
