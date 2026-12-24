// Shows every <time> in the time zone of the person looking at it.
const language = document.documentElement.lang;
const format = new Intl.DateTimeFormat(language, { dateStyle: "long", timeStyle: "short" });
const localDayFormat = new Intl.DateTimeFormat(language, { dateStyle: "long" });
// A day without a time is the same day everywhere.
const dayFormat = new Intl.DateTimeFormat(language, { dateStyle: "long", timeZone: "UTC" });
const relativeFormat = new Intl.RelativeTimeFormat(language, { numeric: "auto" });
const units = [["year", 31536000], ["month", 2592000], ["week", 604800], ["day", 86400], ["hour", 3600], ["minute", 60]];

// "2 hours ago"
function toRelative(date) {
    const seconds = Math.max(0, (Date.now() - date) / 1000);
    const [unit, size] = units.find(([, size]) => seconds >= size) ?? ["second", Infinity]; // "now"
    return relativeFormat.format(-Math.floor(seconds / size), unit);
}

function show(root) {
    for (const time of root.querySelectorAll("time[datetime]")) {
        const date = new Date(time.dateTime);
        if (!time.dateTime.includes("T")) {
            time.textContent = dayFormat.format(date);
        } else if ("day" in time.dataset) {
            time.textContent = localDayFormat.format(date);
        } else if ("relative" in time.dataset) {
            time.textContent = toRelative(date);
            time.title = format.format(date);
        } else {
            time.textContent = format.format(date);
        }
    }
}

show(document);

// Also what htmx puts on the page later.
document.addEventListener("htmx:load", (event) => show(event.target));
