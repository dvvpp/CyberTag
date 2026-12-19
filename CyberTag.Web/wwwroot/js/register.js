const phone = document.getElementById("Input_Phone");
const phoneError = document.getElementById("phone-error");

function validatePhone() {
    const value = phone.value;
    const message = !value.startsWith("+7") ? "Номер должен начинаться с +7."
        : phone.validity.patternMismatch ? "После +7 нужно 10 цифр. Пример: +7 (999) 123-45-67."
        : "";
    phone.setCustomValidity(message);
    phone.setAttribute("aria-invalid", String(Boolean(message)));
    phoneError.className = message ? "field-validation-error" : "field-validation-valid";
    phoneError.textContent = message;
}

phone.addEventListener("focus", () => {
    if (!phone.value) phone.value = "+7";
});
phone.addEventListener("input", validatePhone);
phone.addEventListener("change", validatePhone);
phone.addEventListener("invalid", validatePhone);
