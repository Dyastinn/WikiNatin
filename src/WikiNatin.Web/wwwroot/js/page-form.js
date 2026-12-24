// Protects the text on the New page and Edit page forms: saves it as a draft while someone writes,
// and warns before leaving when the newest text is not in the draft yet.
const form = document.querySelector("[data-page-form]");
const unsavedNote = form.querySelector("[data-unsaved-note]");
const draftNote = form.querySelector("[data-draft-note]");
const templateChoice = document.querySelector("[data-template-choice]");
const draftDelay = 3000;

let hasChanges = !unsavedNote.hidden;
let timer = null;
let draftRequest = null; // Only one at a time, so an older text never replaces a newer one.
let isSending = false;

function planDraft() {
    if (!timer && !draftRequest) {
        timer = setTimeout(saveDraft, draftDelay);
    }
}

async function saveDraft() {
    timer = null;
    hasChanges = false;
    draftRequest = sendDraft();
    const isSaved = await draftRequest;
    draftRequest = null;

    unsavedNote.hidden = isSaved;
    draftNote.hidden = !isSaved;
    if (!isSaved) {
        hasChanges = true; // Tries again when the person writes on.
    } else if (hasChanges) {
        planDraft();
    }
}

async function sendDraft() {
    try {
        const response = await fetch(form.dataset.draftUrl, {
            method: "POST",
            body: new FormData(form),
            redirect: "error", // To the sign-in page, when the person is no longer signed in.
            signal: AbortSignal.timeout(10000),
        });
        return response.ok;
    } catch {
        return false;
    }
}

// Only fields that are saved have a name.
// The tags and attachments are beside the form, so this listens to the whole page.
document.addEventListener("input", (event) => {
    if (event.target.form === form && event.target.name) {
        noteChange();
    }
});
form.addEventListener("change-beside", noteChange); // From attachments.js and tags.js.

function noteChange() {
    hasChanges = true;
    if (templateChoice) {
        templateChoice.hidden = true; // A template never replaces what someone wrote.
    }
    unsavedNote.hidden = !draftNote.hidden;
    planDraft();
}

form.addEventListener("submit", (event) => {
    const button = event.submitter;
    // A double click would save twice, and the second save would look like someone else's.
    if (isSending || (button?.dataset.confirm && !confirm(button.dataset.confirm))) {
        event.preventDefault();
        return;
    }

    isSending = true;
    clearTimeout(timer);
    timer = null;
    if (draftRequest) {
        // Otherwise the draft could arrive after the page is saved, and stay behind.
        event.preventDefault();
        draftRequest.then(() => {
            clearTimeout(timer);
            timer = null;
            HTMLFormElement.prototype.submit.call(withAction(button));
        });
    }
});

// The browser forgets which button was pressed when a script sends the form.
function withAction(button) {
    if (button?.hasAttribute("formaction")) {
        form.action = button.formAction;
    }
    return form;
}

// The browser may show this same form again when someone goes back.
window.addEventListener("pageshow", () => {
    isSending = false;
});

window.addEventListener("beforeunload", (event) => {
    if ((hasChanges || draftRequest) && !isSending) {
        event.preventDefault();
    }
});

document.addEventListener("keydown", (event) => {
    // With Shift, the same keys strike text through.
    if ((event.ctrlKey || event.metaKey) && !event.shiftKey && event.key.toLowerCase() === "s") {
        event.preventDefault();
        form.requestSubmit();
    }
});
