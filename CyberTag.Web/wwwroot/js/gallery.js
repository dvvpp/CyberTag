const viewer = document.getElementById("viewer");
const filters = document.querySelectorAll("[data-filter]");
const shots = [...document.querySelectorAll(".shot")];
let visible = shots;
let current = 0;

for (const filter of filters) {
    filter.addEventListener("click", () => {
        for (const button of filters) button.setAttribute("aria-pressed", String(button === filter));
        const category = filter.dataset.filter;
        for (const shot of shots) shot.hidden = category !== "all" && category !== shot.dataset.category;
        visible = shots.filter(shot => !shot.hidden);
    });
}

function show(index) {
    current = (index + visible.length) % visible.length;
    const photo = visible[current];
    const image = viewer.querySelector("img");
    image.src = photo.href;
    image.alt = photo.querySelector("img").alt;
    viewer.querySelector("span").textContent = image.alt + " · " + (current + 1) + " / " + visible.length;
}

for (const shot of shots) {
    shot.addEventListener("click", event => {
        event.preventDefault();
        show(visible.indexOf(shot));
        viewer.showModal();
    });
}
viewer.querySelector(".close-photo").onclick = () => viewer.close();
viewer.querySelector(".prev-photo").onclick = () => show(current - 1);
viewer.querySelector(".next-photo").onclick = () => show(current + 1);
viewer.addEventListener("keydown", event => {
    if (event.key === "ArrowLeft") show(current - 1);
    if (event.key === "ArrowRight") show(current + 1);
});
viewer.addEventListener("click", event => {
    if (event.target === viewer) viewer.close();
});
