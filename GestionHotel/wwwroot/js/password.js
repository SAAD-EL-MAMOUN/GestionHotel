for (const field of document.querySelectorAll('input[type="password"]')) {
    const wrapper = document.createElement("span");
    wrapper.className = "password-field";
    field.before(wrapper);
    wrapper.append(field);
    const button = document.createElement("button");
    button.type = "button";
    button.className = "password-toggle";
    button.innerHTML = '<svg width="20" height="20" viewBox="0 0 24 24" stroke="currentColor" fill="none" stroke-width="1.8" aria-hidden="true"><path d="M2 12Q12 -3 22 12Q12 27 2 12Z"/><circle cx="12" cy="12" r="3"/><path class="slash" d="M3 3L21 21"/></svg>';
    function update() {
        const visible = field.type === "text";
        button.title = (visible ? "Masquer" : "Afficher") + " le mot de passe";
        button.setAttribute("aria-label", button.title);
        button.setAttribute("aria-pressed", String(visible));
    }
    button.addEventListener("click", () => {
        field.type = field.type === "password" ? "text" : "password";
        update();
    });
    update();
    wrapper.append(button);
}
