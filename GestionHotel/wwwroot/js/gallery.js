const viewer = document.querySelector("#viewer");
const picture = viewer.querySelector("img");
let images = [];
let index = 0;
function showPhoto(next) {
    index = (next + images.length) % images.length;
    picture.src = images[index].src;
    picture.alt = images[index].alt;
    viewer.querySelector("output").textContent = (index + 1) + " / " + images.length;
}
document.querySelectorAll("[data-gallery]").forEach(group => {
    const items = [...group.querySelectorAll("img")];
    items.forEach((img, i) => img.closest("button").addEventListener("click", () => {
        images = items;
        showPhoto(i);
        viewer.showModal();
    }));
});
viewer.querySelector("[data-prev]").onclick = () => showPhoto(index - 1);
viewer.querySelector("[data-next]").onclick = () => showPhoto(index + 1);
viewer.onkeydown = event => {
    if (event.key === "ArrowLeft") showPhoto(index - 1);
    if (event.key === "ArrowRight") showPhoto(index + 1);
};
