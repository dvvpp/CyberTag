const photo = document.getElementById("Photo");
const preview = document.getElementById("photo-preview");
const reset = document.getElementById("reset-photo");
const remove = document.getElementById("RemovePhoto");
const original = preview.getAttribute("src");
let temporaryUrl;

// До нажатия «Сохранить» показываем локальную копию изображения.
function showPhoto() {
    if (temporaryUrl) URL.revokeObjectURL(temporaryUrl);
    const file = photo.files[0];
    const previousError = document.querySelector('[data-valmsg-for="Photo"]');
    if (previousError) previousError.textContent = "";
    const invalid = file && (!["image/jpeg", "image/png", "image/webp"].includes(file.type)
        || file.size > 5 * 1024 * 1024);
    photo.setCustomValidity(invalid ? "Выберите JPG, PNG или WebP до 5 МБ." : "");
    if (file && remove) remove.checked = false;
    if (remove) remove.parentElement.hidden = Boolean(file);
    reset.hidden = !file;
    temporaryUrl = file && !invalid ? URL.createObjectURL(file) : null;
    const src = temporaryUrl || original;
    preview.hidden = !src || Boolean(remove?.checked);
    if (src) preview.src = src;
    else preview.removeAttribute("src");
    if (invalid) photo.reportValidity();
}

photo.addEventListener("change", showPhoto);
reset.onclick = () => {
    photo.value = "";
    showPhoto();
};
remove?.addEventListener("change", showPhoto);
document.addEventListener("paste", event => {
    const file = event.clipboardData?.files[0];
    if (!file?.type.startsWith("image/")) return;
    event.preventDefault();
    const transfer = new DataTransfer();
    transfer.items.add(file);
    photo.files = transfer.files;
    showPhoto();
});
