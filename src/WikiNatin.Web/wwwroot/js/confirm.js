// A button with data-confirm asks first, for what can't be undone.
document.addEventListener("submit", (event) => {
    const question = event.submitter?.dataset.confirm;
    if (question && !confirm(question)) {
        event.preventDefault();
    }
});
