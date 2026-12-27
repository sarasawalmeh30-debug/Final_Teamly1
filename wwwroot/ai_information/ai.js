document.addEventListener("DOMContentLoaded", () => {
    const title = document.querySelector(".ai-intro h1");
    if (title && !window.matchMedia("(prefers-reduced-motion: reduce)").matches) {
        const titleText = title.textContent.trim();
        const fragment = document.createDocumentFragment();
        let characterIndex = 0;
        let word;

        title.setAttribute("aria-label", titleText);
        Array.from(titleText).forEach((character) => {
            if (/\s/.test(character)) {
                fragment.append(document.createTextNode(character));
                word = null;
                return;
            }

            const letter = document.createElement("span");
            letter.className = "ai-title-char";
            letter.setAttribute("aria-hidden", "true");
            letter.style.setProperty("--char-index", characterIndex++);
            letter.textContent = character;
            if (!word) {
                word = document.createElement("span");
                word.className = "ai-title-word";
                fragment.append(word);
            }
            word.append(letter);
        });
        title.replaceChildren(fragment);
    }

    const services = document.querySelectorAll(".ai-service");
    const talk = document.querySelector(".ai-talk");
    const calm = window.matchMedia("(prefers-reduced-motion: reduce)").matches;
    let activeIndex = 0;
    let autoCycle;
    let answer;

    const showService = (button, animate = true) => {
        services.forEach((item) => item.setAttribute("aria-pressed", String(item === button)));
        activeIndex = Array.from(services).indexOf(button);

        talk.querySelector(".ai-talk-topic i").className = `fa ${button.dataset.icon}`;
        talk.querySelector(".ai-talk-topic h3").textContent = button.dataset.title;
        talk.querySelector(".ai-bubble--you").textContent = button.dataset.question;
        talk.querySelector(".ai-bubble--ai p").textContent = button.dataset.description;

        window.clearTimeout(answer);
        talk.classList.remove("is-typing", "is-new");
        if (!animate || calm) return;

        // Show the typing dots for a moment before the answer.
        void talk.offsetWidth;
        talk.classList.add("is-typing", "is-new");
        answer = window.setTimeout(() => {
            talk.classList.remove("is-typing");
            }, 1000);
    };

    // A click restarts the wait, so the chosen service stays for a full turn before the next one.
    const startCycle = () => {
        window.clearInterval(autoCycle);
        autoCycle = window.setInterval(() => {
            if (document.hidden) return;
            activeIndex = (activeIndex + 1) % services.length;
            showService(services[activeIndex]);
        }, 8000);
    };

    services.forEach((button) => {
        button.addEventListener("click", () => {
            talk.querySelector(".ai-talk-body").setAttribute("aria-live", "polite");
            showService(button);
            startCycle();
        });
    });

    if (services.length && talk) {
        showService(services[0], false);
        startCycle();
    }
});
