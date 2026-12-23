(() => {
    const bookings=()=>document.querySelectorAll("main [data-booking]");
    if(bookings().length){
        let editing=false;
        document.addEventListener("input",e=>{if(!e.target.closest("dialog")) editing=true;});
        document.addEventListener("pointerdown",e=>{if(e.target.matches("canvas") && !e.target.closest("dialog")) editing=true;});
        setInterval(async()=>{
            if(document.hidden || editing || document.querySelector("dialog[open]")) return;
            try{
                const r=await fetch("/Bookings/Versions",{cache:"no-store"});
                if(!r.ok) return;
                const versions=new Map((await r.json()).map(b=>[b.id,b.version]));
                const changed=Array.from(bookings(),el=>el.dataset).some(b=>
                    versions.get(Number(b.booking))>Number(b.version) || b.pickup && Date.parse(b.pickup)<Date.now());
                if(changed && !editing && !document.querySelector("dialog[open],form:focus-within")) location.reload();
            } catch { /* Keep the page usable during a network interruption. */ }
        },15000);
    }
    for(const pay of document.querySelectorAll("[data-pay]")) pay.onclick = () => reviewCliqPayment({
        title:pay.dataset.title, amount:Number(pay.dataset.amount), endpoint:pay.dataset.pay,
        onComplete() { pay.disabled=true; pay.textContent="Recorded · refresh booking"; }
    });
    function bindInspection(form) {
        const pieces = form.querySelectorAll(".check-piece");
        if (!pieces.length) return;
        function update() {
            let total = 0;
            for (const piece of pieces) {
                const returned = piece.querySelector("[data-returned]").valueAsNumber;
                const damaged = piece.querySelector("[data-damaged]");
                damaged.max = String(Number.isFinite(returned) ? returned : piece.dataset.quantity);
                const missing = Number(piece.dataset.quantity) - returned;
                const broken = damaged.valueAsNumber;
                const valid = Number.isInteger(missing) && missing >= 0 && Number.isInteger(broken) && broken >= 0 && broken <= returned;
                piece.querySelector("output").textContent = valid
                    ? (returned-broken)+" intact · "+broken+" damaged · "+missing+" missing"
                    : "Check the quantities.";
                for (const label of piece.querySelectorAll("[data-fee]")) {
                    const count = label.dataset.fee==="Damage" ? broken : missing;
                    const select = label.querySelector("select");
                    label.hidden = select.disabled = !valid || count===0;
                    const option = select.selectedOptions[0];
                    select.setCustomValidity(!select.disabled && count>Number(option.dataset.max) ? "Quantity exceeds the agreed fee limit." : "");
                    if (!select.disabled && option.value) total += Math.round(Number(option.dataset.price)*100)*count;
                }
            }
            form.querySelector(".inspection-sum").textContent = "Compensation requested: "+(total/100).toFixed(2)+" JOD";
        }
        form.addEventListener("input",update);
        update();
    }
    function bindForms(root){
    const add=root.querySelector("[data-add]");
    if(add) add.onclick=()=>{
        const rows=root.querySelectorAll("[data-items]");
        const row=rows[0].cloneNode(true);
        for(const input of row.querySelectorAll("input")){
            input.value="";
            input.name=input.name.replace("[0]","["+rows.length+"]");
        }
        add.before(row);
        row.querySelector("input").focus();
    };
    for (const form of root.querySelectorAll("form.flow-card[enctype]")){
        bindInspection(form);
        const pad=form.querySelector("canvas");
        let signed=false;
        if(pad){
            const ctx=pad.getContext("2d");
            ctx.lineWidth=4;
            ctx.strokeStyle="#244832";
            ctx.lineCap="round";
            const point=e=>[e.offsetX*pad.width/pad.clientWidth,e.offsetY*pad.height/pad.clientHeight];
            pad.onpointerdown=e=>{
                pad.setPointerCapture(e.pointerId);
                ctx.beginPath();
                ctx.moveTo(...point(e));
            };
            pad.onpointermove=e=>{
                if(!pad.hasPointerCapture(e.pointerId))return;
                ctx.lineTo(...point(e));
                ctx.stroke();
                signed=true;
            };
            form.querySelector("[data-clear]").onclick=()=>{
                ctx.clearRect(0,0,pad.width,pad.height);
                signed=false;
            };
        }
        form.onsubmit=e=>{
            if (form.elements.Pickup) {
                const hour = Number(form.querySelector("[data-hour]").value) % 12
                    + (form.querySelector("[data-period]").value === "PM" ? 12 : 0);
                form.elements.Pickup.value = form.querySelector("[data-day]").value + "T"
                    + String(hour).padStart(2, "0") + ":" + form.querySelector("[data-minute]").value;
            }
            const files=[...(form.elements.Photos?.files||[])];
            const error=pad&&!signed?"Draw your signature first.":files.length>5||files.some(f=>f.size>10000000)||files.reduce((sum,f)=>sum+f.size,0)>30000000?"Choose up to 5 photos, 10 MB each, 30 MB total.":"";
            if(error){e.preventDefault();form.querySelector("[role=alert]").textContent=error;return;}
            if(pad) form.elements.Signature.value=pad.toDataURL();
            form.querySelector("button:not([type])").disabled=true;
        };
    }
    }
    bindForms(document);
    document.addEventListener("booking:loaded",event=>bindForms(event.target));
})();