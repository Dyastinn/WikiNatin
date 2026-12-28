// The X behind the name of a space in the search box: from then on it searches all spaces. What was typed stays.
for (const link of document.querySelectorAll("[data-leave-place]")) {
    link.addEventListener("click", (event) => {
        event.preventDefault();
        const words = link.closest("form").elements.q;
        words.setAttribute("aria-label", link.dataset.leavePlace);
        link.closest(".search-place").remove();
        words.focus();
    });
}
