// A demo card form. It is checked in the browser only: nothing typed here is sent, stored or logged.
// The payment itself is the JoPACC CliQ sandbox request below.
const demoCard = (() => {
    const testNumbers = ["4242424242424242", "4111111111111111", "5555555555554444", "5105105105105100"];
    const digits = value => value.replace(/[\u0660-\u0669]/g, d => d.charCodeAt(0) - 0x660).replace(/\D/g, "");
    const passesLuhn = number => [...number].reverse().reduce((sum, d, i) => {
        const n = i % 2 ? d * 2 : +d;
        return sum + (n > 9 ? n - 9 : n);
    }, 0) % 10 === 0;
    const format = {
        number: value => digits(value).slice(0, 16).replace(/(.{4})(?=.)/g, "$1 "),
        expiry: value => {
            let d = digits(value).slice(0, 4);
            if (/^[2-9]/.test(d)) d = ("0" + d).slice(0, 4);
            return d.length > 2 ? d.slice(0, 2) + "/" + d.slice(2) : d;
        },
        cvv: value => digits(value).slice(0, 3)
    };
    const check = {
        name: value => !value.trim() ? "Enter the cardholder name."
            : /^[\p{L}\p{M}][\p{L}\p{M} .'\-]+$/u.test(value.trim()) ? "" : "Use letters only in the cardholder name.",
        number: value => {
            const number = digits(value);
            if (!number) return "Enter the card number.";
            if (number.length < 16) return "The card number must have 16 digits.";
            if (!passesLuhn(number)) return "This card number is not valid. Check the digits.";
            return testNumbers.includes(number) ? "" : "Do not enter a real card. Use the test card 4242 4242 4242 4242.";
        },
        expiry: value => {
            if (!value) return "Enter the expiration date.";
            const [month, year] = value.split("/").map(Number);
            if (!/^\d\d\/\d\d$/.test(value) || month < 1 || month > 12) return "Enter the date as MM/YY.";
            return new Date(2000 + year, month, 1) > new Date() ? "" : "This card has expired.";
        },
        cvv: value => !value ? "Enter the CVV." : value.length === 3 ? "" : "The CVV must have 3 digits."
    };
    const field = (key, label, attributes) => `
        <div class="card-field"><label for="card-${key}">${label}</label>
            <input id="card-${key}" data-card="${key}" autocomplete="off" aria-describedby="card-${key}-error" ${attributes}>
            <p class="card-error" id="card-${key}-error" aria-live="polite"></p></div>`;
    const html = `
        <fieldset class="demo-card">
            <legend>Card details <small>Demo only</small></legend>
            ${field("name", "Cardholder name", 'type="text" maxlength="60" placeholder="Name on card" dir="auto"')}
            ${field("number", "Card number", 'type="text" inputmode="numeric" placeholder="4242 4242 4242 4242" dir="ltr"')}
            <div class="card-row">
                ${field("expiry", "Expiration date", 'type="text" inputmode="numeric" placeholder="MM/YY" dir="ltr"')}
                ${field("cvv", "CVV", 'type="password" inputmode="numeric" placeholder="123" dir="ltr"')}
            </div>
            <p class="card-help">Use a test card only. These details are not sent or saved.</p>
        </fieldset>`;

    function attach(box, submit) {
        const inputs = [...box.querySelectorAll("[data-card]")];
        const validate = input => {
            const problem = check[input.dataset.card](input.value);
            document.getElementById(input.id + "-error").textContent = problem;
            input.removeAttribute("aria-invalid");
            if (problem) input.setAttribute("aria-invalid", "true");
            return !problem;
        };
        for (const input of inputs) {
            input.addEventListener("input", () => {
                const tidy = format[input.dataset.card];
                if (tidy) {
                    // Keep the cursor after the same digit when a space or slash is added.
                    const atEnd = input.selectionStart === input.value.length;
                    const before = digits(input.value.slice(0, input.selectionStart)).length;
                    input.value = tidy(input.value);
                    if (!atEnd) {
                        let place = 0;
                        for (let seen = 0; seen < before && place < input.value.length; place++) if (/\d/.test(input.value[place])) seen++;
                        input.setSelectionRange(place, place);
                    }
                }
                if (input.hasAttribute("aria-invalid")) validate(input);
            });
            input.addEventListener("blur", () => { if (input.value) validate(input); });
            input.addEventListener("keydown", event => { if (event.key === "Enter") { event.preventDefault(); submit(); } });
        }
        return {
            valid() {
                const wrong = inputs.filter(input => !validate(input));
                wrong[0]?.focus();
                return !wrong.length;
            },
            clear() {
                inputs.forEach(input => { input.value = ""; });
                box.hidden = true;
            }
        };
    }
    return { html, attach };
})();

window.reviewCliqPayment = function ({ title, amount, endpoint, subscriptionId, onComplete }) {
    const dialog = document.createElement("dialog");
    dialog.className = "cliq-review";
    dialog.setAttribute("aria-labelledby", "cliq-title");
    dialog.innerHTML = `
        <header><span><i class="fa fa-bank" aria-hidden="true"></i> JoPACC · CliQ</span><small>Sandbox</small></header>
        <section>
            <h2 id="cliq-title">Review payment</h2>
            <p class="cliq-name" dir="auto"></p>
            <strong class="cliq-amount"></strong>
            ${demoCard.html}
            <p class="cliq-note">This is a test payment. No money will leave your account.</p>
            <p role="status"></p>
            <button type="button" class="cliq-confirm">Pay now</button>
            <button type="button" class="cliq-cancel">Cancel</button>
        </section>`;
    const confirm = dialog.querySelector(".cliq-confirm");
    const cancel = dialog.querySelector(".cliq-cancel");
    const status = dialog.querySelector("[role=status]");
    const heading = dialog.querySelector("h2");
    const card = demoCard.attach(dialog.querySelector(".demo-card"), () => confirm.click());
    let cardChecked = false;
    dialog.querySelector(".cliq-name").textContent = title;
    dialog.querySelector(".cliq-amount").textContent = amount.toFixed(2) + " JOD";
    dialog.addEventListener("cancel", event => {
        if (confirm.disabled) event.preventDefault();
    });
    dialog.addEventListener("close", () => dialog.remove());
    cancel.onclick = () => dialog.close();
    confirm.onclick = async () => {
        // The card is asked for once. A retry checks the same JoPACC payment.
        if (!cardChecked) {
            if (!card.valid()) return;
            cardChecked = true;
            card.clear();
        }
        confirm.disabled = cancel.disabled = true;
        confirm.textContent = "Checking with JoPACC…";
        status.textContent = "";
        try {
            const result = await window.TEAMLY.request("/api/payments/jopacc/" + endpoint, {
                method: "POST", body: { amount, subscriptionId }
            });
            if (result.status === "SimulatedCompleted") {
                dialog.classList.add("cliq-success");
                heading.textContent = "Test payment complete";
                status.textContent = "Reference · " + result.reference;
                cancel.hidden = true;
                confirm.textContent = subscriptionId === undefined ? "View payment history" : "Open dashboard";
                confirm.onclick = () => window.location.assign(subscriptionId === undefined
                    ? "/Client/PaymentHistory/Index" : "/Provider/Dashboard/Index");
                onComplete();
            } else {
                status.textContent = "Awaiting confirmation from JoPACC.";
                confirm.textContent = "Check status";
            }
        } catch (error) {
            status.textContent = error.message;
            confirm.textContent = "Retry";
        } finally {
            confirm.disabled = cancel.disabled = false;
        }
    };
    document.body.append(dialog);
    dialog.showModal();
};
