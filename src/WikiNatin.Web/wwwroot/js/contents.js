// Marks the heading that is being read, in the tree at the left.
const links = [...document.querySelectorAll(".tree .contents a")];
const sidebar = document.querySelector(".sidebar");
const headings = links.map((link) => document.getElementById(link.hash.slice(1)));

let marked = -1;

function update() {
    const atEnd = document.documentElement.scrollHeight - innerHeight - scrollY < 5 && scrollY > 0;
    let current = headings.findLastIndex((heading) => heading.getBoundingClientRect().top < 100);

    // The last headings of a page may never reach the top. After a click on one, that is the one.
    const chosen = headings.findIndex((heading) => `#${heading.id}` === location.hash);
    if (atEnd && chosen > current) {
        current = chosen;
    }

    if (current === marked) {
        return;
    }

    marked = current;
    for (const [index, link] of links.entries()) {
        if (index === current) {
            link.setAttribute("aria-current", "true");
        } else {
            link.removeAttribute("aria-current");
        }
    }

    // A long tree scrolls along, but not the page itself.
    const link = links[current]?.getBoundingClientRect();
    const view = sidebar.getBoundingClientRect();
    if (link && (link.top < view.top || link.bottom > Math.min(view.bottom, innerHeight))) {
        sidebar.scrollTop += link.top - view.top - view.height / 2;
    }
}

addEventListener("scroll", update, { passive: true });
addEventListener("resize", update);
addEventListener("hashchange", update);
update();
