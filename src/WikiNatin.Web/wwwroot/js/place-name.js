// Keeps the typed name on the Copy page when another place is opened (Copy.cshtml).
document.addEventListener("click", (event) => {
    const link = event.target.closest?.("[data-places] a");
    if (link) {
        const url = new URL(link.href);
        url.searchParams.set("name", document.querySelector('[name="Form.Name"]').value);
        link.href = url;
    }
});
