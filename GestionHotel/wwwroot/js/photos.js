const gallery = document.querySelector("[data-photos]");
const preview = gallery.querySelector("[data-preview]");
gallery.addEventListener("change", event => {
    const field = event.target;
    if (field.type !== "file") return;
    const files = [...field.files];
    field.setCustomValidity(files.some(file => file.size > 5242880) ? "5 Mo maximum par photo." : "");
    field.reportValidity();
    if (field.name === "photo") preview.replaceChildren();
    for (const file of files) {
        const img = field.multiple ? new Image(150, 110) : field.closest(".border").querySelector("img");
        const url = URL.createObjectURL(file);
        img.onload = () => URL.revokeObjectURL(url);
        img.src = url;
        img.style.objectFit = "cover";
        if (field.multiple) preview.append(img);
    }
});
