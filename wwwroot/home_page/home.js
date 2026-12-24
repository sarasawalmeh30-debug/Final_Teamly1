
const talkToAiLink = document.getElementById("talkToAiLink");
if (talkToAiLink) {
    window.TEAMLY.me().then(() => { talkToAiLink.href = "/Client/AiChat/Index"; }).catch(() => {});
}

async function initServiceCarousel() {
    const carousel = document.getElementById("carousel");
    const originals = [...carousel.querySelectorAll(".carousel-card")];
    try {
        const services = await window.TEAMLY.request("/api/services");
        const existing = new Map(originals.map((card,i)=>[card.dataset.service,i]));
        services.sort((a,b)=>(existing.get(a.name) ?? Infinity)-(existing.get(b.name) ?? Infinity));
        const items = services.map((service,i)=>{
            const original = originals[existing.get(service.name)];
            const card = (original || originals[0]).cloneNode(true);
            card.dataset.index = i;
            card.dataset.service = service.name; // The visible name is translated in Arabic.
            const image = card.querySelector("img");
            image.src = service.imageUrl || original?.querySelector("img").src || "/img/Halls.jpeg";
            image.alt = service.name;
            card.querySelector("h3").textContent = service.name;
            card.querySelector("p").textContent = original?.querySelector("p").textContent || service.description || "Explore providers for this service.";
            return card;
        });
        carousel.replaceChildren(...items);
        if (items.length < 2) document.querySelectorAll(".carousel-btn").forEach(btn=>btn.hidden=true);
        if (!items.length) { carousel.textContent="No services available yet."; return; }
    } catch (error) {
        console.warn("Using the default service cards.", error);
    }
    const cards = document.querySelectorAll('.carousel-card');
    const prevBtn = document.getElementById('prevBtn');
    const nextBtn = document.getElementById('nextBtn');
    const dotsContainer = document.getElementById('dotsContainer');
    
    let currentIndex = Math.min(1, cards.length-1); // البطاقة الافتراضية في المنتصف
    
    // إنشاء النقاط بناءً على عدد الكاردات
    cards.forEach((_, index) => {
        const dot = document.createElement('div');
        dot.classList.add('dot');
        if (index === currentIndex) dot.classList.add('active');
        dot.addEventListener('click', () => {
            currentIndex = index;
            updateCarousel();
        });
        dotsContainer.appendChild(dot);
    });
    
    const dots = document.querySelectorAll('.dot');
    
    function updateCarousel() {
        const totalCards = cards.length;
        const sideDistance = Math.min(235, window.innerWidth * 0.31);
        
        cards.forEach((card, index) => {
            // حساب المسافة النسبية لكل كارد مقارنة بالكارد الحالي
            let offset = (index - currentIndex + totalCards) % totalCards;
            
            // تعديل لحساب الأبعاد بطريقة دائرية (Circular logic)
            if (offset > totalCards / 2) {
                offset -= totalCards;
            }
    
            // تطبيق التنسيقات بناءً على موقع الكارد (المتوسط، اليمين، اليسار، والخلف)
            if (offset === 0) {
                // الكارد النشط في المنتصف
                card.style.transform = 'translateX(0) translateY(0) scale(1.02) rotateY(0deg) translateZ(80px)';
                card.style.zIndex = '10';
                card.style.opacity = '1';
                card.style.filter = 'brightness(1)';
                card.style.pointerEvents = 'auto';
            } else if (offset === 1) {
                // الكارد على اليمين القريب
                card.style.transform = `translateX(${sideDistance}px) translateY(14px) scale(0.82) rotateY(-12deg) translateZ(-60px)`;
                card.style.zIndex = '6';
                card.style.opacity = '0.88';
                card.style.filter = 'brightness(0.82)';
                card.style.pointerEvents = 'auto';
            } else if (offset === -1 || offset === totalCards - 1) {
                // الكارد على اليسار القريب
                card.style.transform = `translateX(${-sideDistance}px) translateY(14px) scale(0.82) rotateY(12deg) translateZ(-60px)`;
                card.style.zIndex = '6';
                card.style.opacity = '0.88';
                card.style.filter = 'brightness(0.82)';
                card.style.pointerEvents = 'auto';
            } else {
                const direction = Math.sign(offset);
                const distance = 350 + (Math.abs(offset) - 2) * 170;
                const visibleLayer = Math.abs(offset) === 2;
                card.style.transform = `translateX(${direction * distance}px) translateY(28px) scale(${visibleLayer ? 0.7 : 0.54}) rotateY(${direction * -17}deg) translateZ(-180px)`;
                card.style.zIndex = visibleLayer ? '3' : '1';
                card.style.opacity = visibleLayer ? '0.7' : '0';
                card.style.filter = 'brightness(0.65)';
                card.style.pointerEvents = visibleLayer ? 'auto' : 'none';
            }
        });
    
        // تحديث تفعيل النقاط
        dots.forEach((dot, idx) => {
            dot.classList.toggle('active', idx === currentIndex);
        });
    }
    
    // الضغط على الكاردات نفسها ليتم جلبها للأمام
    cards.forEach((card, index) => {
        card.addEventListener('click', () => {
            if (index !== currentIndex) {
                currentIndex = index;
                updateCarousel();
                return;
            }
    
            const service = card.dataset.service;
            if (!service) return;
            window.location.href = `/Client/Marketplace/Index?service=${encodeURIComponent(service)}`;
        });
        card.setAttribute('role', 'link');
        card.setAttribute('tabindex', '0');
        card.setAttribute('aria-label', `Browse ${card.dataset.service} providers`);
        card.addEventListener('keydown', event => {
            if (event.key === 'Enter' || event.key === ' ') {
                event.preventDefault();
                if (index !== currentIndex) {
                    currentIndex = index;
                    updateCarousel();
                } else {
                    card.click();
                }
            }
        });
    });
    
    window.addEventListener('resize', updateCarousel);
    
    // أزرار التالي والسابق
    nextBtn.addEventListener('click', () => {
        currentIndex = (currentIndex + 1) % cards.length;
        updateCarousel();
    });
    
    prevBtn.addEventListener('click', () => {
        currentIndex = (currentIndex - 1 + cards.length) % cards.length;
        updateCarousel();
    });
    
    // التشغيل الأولي لتنظيم الكاردات
    updateCarousel();
    
    }
initServiceCarousel();

// Reveal the home page copy section by section as it enters the viewport.
const homeMain = document.querySelector('main');
const ctaSection = document.querySelector('.cta-section');
const reducedMotion = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
const homeTextSelector = 'h1, h2, h3, p, .section-label, .hero-label, .card-btn, .step-number, .faq-item summary, .hero-actions .btn';

if (homeMain && !reducedMotion && 'IntersectionObserver' in window) {
    const homeText = Array.from(homeMain.querySelectorAll(homeTextSelector))
        .filter((item) => !item.closest('.cta-section, .carousel-card'));
    const revealGroups = new Map();
    homeText.forEach((item) => {
        const group = item.closest('.hero-content, .header-content, .section-heading, .option-card, .carousel-card, .step-card, .benefit-card, .faq-item') || item.parentElement;
        if (!revealGroups.has(group)) revealGroups.set(group, []);
        revealGroups.get(group).push(item);
        item.classList.add('scroll-reveal');
    });
    revealGroups.forEach((items) => {
        items.forEach((item, index) => item.style.setProperty('--home-reveal-delay', `${Math.min(index, 3) * 110}ms`));
    });
    document.body.classList.add('js-home-scroll-motion');

    const homeTextObserver = new IntersectionObserver((entries) => {
        entries.forEach((entry) => {
            entry.target.classList.toggle('is-revealed', entry.isIntersecting);
        });
    }, { threshold: 0.18, rootMargin: '0px 0px -6% 0px' });
    homeText.forEach((item) => homeTextObserver.observe(item));
}

// Reveal the home page CTA in sequence as it enters view.
const ctaButton = ctaSection && ctaSection.querySelector('.btn-cta');

if (ctaSection && !reducedMotion && 'IntersectionObserver' in window) {
    document.body.classList.add('js-cta-motion');
    const sectionObserver = new IntersectionObserver((entries) => {
        entries.forEach((entry) => ctaSection.classList.toggle('is-visible', entry.isIntersecting));
    }, { threshold: 0.18 });
    sectionObserver.observe(ctaSection);

    const revealItems = ctaSection.querySelectorAll('.cta-reveal');
    const textObserver = new IntersectionObserver((entries) => {
        entries.forEach((entry) => {
            entry.target.classList.toggle('is-revealed', entry.isIntersecting);
        });
    }, { threshold: 0.35, rootMargin: '0px 0px -8% 0px' });
    revealItems.forEach((item) => textObserver.observe(item));
} else if (ctaSection) {
    ctaSection.classList.add('is-visible');
    ctaSection.querySelectorAll('.cta-reveal').forEach((item) => item.classList.add('is-revealed'));
}

if (ctaButton && !reducedMotion) {
    ctaButton.addEventListener('click', (event) => {
        if (event.button !== 0 || event.metaKey || event.ctrlKey || event.shiftKey || event.altKey) return;
        event.preventDefault();
        const colors = ['#A8C9A5', '#6F9B73', '#D7BC78', '#FFFFFF'];
        for (let index = 0; index < 32; index += 1) {
            const spark = document.createElement('span');
            const isBubble = index < 24;
            const angle = (Math.PI * 2 * index) / 32 + Math.random() * 0.3;
            const distance = isBubble ? 36 + Math.random() * 54 : 24 + Math.random() * 32;
            spark.className = isBubble ? 'cta-click-bubble' : 'cta-click-spark';
            spark.style.setProperty('--spark-x', `${Math.cos(angle) * distance}px`);
            spark.style.setProperty('--spark-y', `${Math.sin(angle) * distance}px`);
            spark.style.setProperty('--spark-color', colors[index % colors.length]);
            if (isBubble) spark.style.setProperty('--bubble-size', `${6 + Math.random() * 10}px`);
            ctaButton.appendChild(spark);
            spark.addEventListener('animationend', () => spark.remove(), { once: true });
        }
        window.setTimeout(() => { window.location.href = ctaButton.href; }, 380);
    });
}

