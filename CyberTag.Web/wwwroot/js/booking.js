const players = document.getElementById("Input_PlayersCount");
const birthday = document.getElementById("Birthday");
const total = document.getElementById("booking-total");
const formatRubles = new Intl.NumberFormat("ru-RU", {
    style: "currency",
    currency: "RUB",
    maximumFractionDigits: 0
});

function updateTotal() {
    const rate = Number(total.dataset.unitPrice);
    const hours = Number(total.dataset.hours);
    const discount = birthday.checked ? Number(total.dataset.discount) : 0;
    document.getElementById("price-detail").textContent = validPlayerCount()
        ? rate + " ₽ × " + players.value + " чел. × " + hours + " ч" + (discount ? " − " + discount + "%" : "")
        : "";
    total.textContent = validPlayerCount()
        ? formatRubles.format(players.valueAsNumber * rate * hours * (100 - discount) / 100)
        : "—";
}
birthday.addEventListener("change", updateTotal);
window.addEventListener("pageshow", updateTotal);
players.addEventListener("input", updateTotal);
updateTotal();

function validPlayerCount() {
    return players.value && players.validity.valid;
}

for (const link of document.querySelectorAll("a.calendar-option")) {
    link.addEventListener("click", () => {
        if (!link.hasAttribute("href")) return;
        const url = new URL(link.href);
        if (validPlayerCount()) {
            url.searchParams.set("players", players.value);
        } else {
            url.searchParams.delete("players");
        }
        url.searchParams.set("birthday", String(birthday.checked));
        link.href = url.toString();
    });
}

const slots = [...document.querySelectorAll(".slot-option[data-start]")];
const days = [...document.querySelectorAll("[data-last-start]")];
const submit = document.querySelector(".booking-form button[type=submit]");
const empty = document.getElementById("no-booking-slots");
let expiryTimer;

function hideElapsedTimes() {
    clearTimeout(expiryTimer);
    const now = Date.now();
    let nextChange = Infinity;
    for (const slot of slots) {
        const start = Date.parse(slot.dataset.start);
        const input = slot.querySelector("input");
        slot.hidden = input.disabled = start <= now;
        if (slot.hidden) input.checked = false;
        else nextChange = Math.min(nextChange, start);
    }
    for (const day of days) {
        const start = Date.parse(day.dataset.lastStart);
        if (start <= now) {
            day.removeAttribute("href");
            day.removeAttribute("aria-current");
            day.setAttribute("aria-disabled", "true");
            day.classList.add("is-unavailable");
        } else {
            nextChange = Math.min(nextChange, start);
        }
    }

    const available = slots.some(slot => !slot.hidden);
    submit.disabled = !available;
    empty.hidden = available;
    if (Number.isFinite(nextChange)) {
        expiryTimer = setTimeout(hideElapsedTimes, Math.min(nextChange - now, 60_000));
    }
}
hideElapsedTimes();
window.addEventListener("pageshow", hideElapsedTimes);
document.addEventListener("visibilitychange", hideElapsedTimes);

for (const form of document.querySelectorAll(".cancel-booking")) {
    form.addEventListener("submit", (event) => {
        if (!window.confirm("Отменить бронь? Это время снова станет доступно в календаре.")) {
            event.preventDefault();
        }
    });
}
