// Shows the button after scrolling down one screen, or at the end of a shorter page.
const button = document.querySelector(".back-to-top");

function update() {
    const left = document.documentElement.scrollHeight - innerHeight - scrollY;
    button.classList.toggle("is-shown", scrollY > innerHeight || (scrollY > 200 && left < 50));
}

addEventListener("scroll", update, { passive: true });
addEventListener("resize", update);
update();

button.addEventListener("click", () => {
    const isCalm = matchMedia("(prefers-reduced-motion: reduce)").matches;
    scrollTo({ top: 0, behavior: isCalm ? "instant" : "smooth" });
    button.blur();
});
