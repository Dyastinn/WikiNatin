// Light or dark, as the guest chose it in Account settings. Kept in this browser, because there is no server.
const page = document.documentElement;

// Fails when a browser blocks storage. Then the choice only counts for the open page.
try {
    page.dataset.theme = localStorage.getItem("theme") ?? "device";
} catch {
    // Same as the device.
}

document.addEventListener("DOMContentLoaded", () => {
    const choice = document.querySelector("select[name=theme]");
    if (!choice) {
        return;
    }

    choice.value = page.dataset.theme === "device" ? "" : page.dataset.theme;
    choice.form.addEventListener("submit", (event) => {
        event.preventDefault();
        page.dataset.theme = choice.value || "device";
        try {
            localStorage.setItem("theme", page.dataset.theme);
        } catch {
            // See above.
        }
    });
});
