// A butterfly flies down the page with the visitor. It writes the name of each section with glitter, then rests beside the content.
function initButterfly() {
    const parts = ['far', 'near', 'body'].map(name => {
        const image = new Image();
        image.src = `/home_page/butterfly-${name}.webp`;
        image.alt = '';
        return image;
    });
    const butterfly = document.createElement('div');
    butterfly.className = 'home-butterfly';
    butterfly.setAttribute('aria-hidden', 'true');
    const glow = document.createElement('div');
    glow.className = 'home-butterfly-glow';
    glow.append(...parts);
    butterfly.append(glow);
    const glitter = document.createElement('canvas');
    glitter.className = 'butterfly-glitter';
    glitter.setAttribute('aria-hidden', 'true');
    document.body.append(glitter, butterfly);

    const [far, near, body] = parts;
    const clamp = (value, low, high) => Math.min(high, Math.max(low, value));
    const hero = document.querySelector('.hero');
    const darkAreas = document.querySelectorAll('.hero, .support-frame');
    const boost = hero ? .28 : 0;
    let x, y, vx = 0, vy = 0, facing = 1, turn = 1, tilt = 0, wing = 0, effort = 0, size = 1 + boost;
    let lastScroll = window.scrollY, lastTime = performance.now();

    const signs = Array.from(document.querySelectorAll('main :is(.section-label, .cta-eyebrow, .eyebrow, .page-label)'), element => ({ element, written: false }));
    const colors = ['#C9A24B', '#E3C878', '#D7BC78', '#7FAE83', '#4F8A59'];
    const pen = glitter.getContext('2d');
    let writing = null, sparks = [], owed = 0;
    const isMirrored = () => document.documentElement.dir === 'rtl';
    const ink = (sign, amount) => sign.element.style.setProperty('--ink', (amount * 116 - 16).toFixed(1));

    function spark(fromX, fromY, toX, toY, life) {
        if (sparks.length > 260) return;
        sparks.push({ fromX, fromY, toX, toY, life, age: 0, bend: (Math.random() - .5) * 46, radius: 1.6 + Math.random() * 3.4, spin: Math.random() * Math.PI, color: colors[Math.floor(Math.random() * colors.length)] });
    }

    // Choose the section name in view, and move the pen along it once the butterfly is there.
    function write(passed) {
        const top = 96, bottom = window.innerHeight * .84;
        signs.forEach(sign => {
            const box = sign.element.getBoundingClientRect();
            const gone = box.bottom < 0 || box.top > window.innerHeight;
            if (gone && (sign.written || writing?.sign === sign)) {
                sign.written = false;
                sign.element.classList.remove('is-written');
                ink(sign, 0);
                if (writing?.sign === sign) writing = null;
            }
            if (!writing && !sign.written && box.width && box.top > top && box.bottom < bottom) {
                writing = { sign, progress: 0, waited: 0, time: clamp(sign.element.textContent.trim().length * .085, .9, 1.9) };
            }
        });
        if (!writing) return;

        const { sign } = writing;
        const box = sign.element.getBoundingClientRect();
        const along = isMirrored() ? 1 - writing.progress : writing.progress;
        writing.x = box.left + box.width * along;
        writing.y = box.top + box.height / 2;
        writing.waited += passed;
        if (!writing.started && writing.waited < 1.9 && Math.hypot(x - writing.x, y - (box.top - butterfly.offsetHeight * .34)) > 60) return;

        writing.started = true;
        writing.progress = Math.min(1, writing.progress + passed / writing.time);
        ink(sign, writing.progress);
        owed += passed * 95;
        for (; owed >= 1; owed -= 1) {
            spark(x + (Math.random() - .5) * 26, y + (Math.random() - .3) * 30, writing.x + (Math.random() - .5) * 30, box.top + box.height * (.2 + Math.random() * .7), .5 + Math.random() * .55);
        }
        if (writing.progress < 1) return;

        sign.written = true;
        sign.element.classList.add('is-written');
        for (let index = 0; index < 26; index += 1) {
            const spotX = box.left + Math.random() * box.width, spotY = box.top + Math.random() * box.height;
            spark(spotX, spotY, spotX + (Math.random() - .5) * 34, spotY + (Math.random() - .65) * 34, .7 + Math.random() * .9);
        }
        writing = null;
    }

    function drawGlitter(passed, scrolled) {
        const scale = Math.min(window.devicePixelRatio || 1, 2);
        const width = Math.round(glitter.clientWidth * scale), height = Math.round(glitter.clientHeight * scale);
        if (glitter.width !== width || glitter.height !== height) { glitter.width = width; glitter.height = height; }
        else if (sparks.length || glitter.dataset.used) pen.clearRect(0, 0, width, height);
        glitter.dataset.used = sparks.length ? '1' : '';
        sparks = sparks.filter(item => (item.age += passed) < item.life);
        sparks.forEach(item => {
            item.fromY -= scrolled; item.toY -= scrolled;
            const part = item.age / item.life, moved = 1 - (1 - part) ** 3;
            const side = Math.sin(moved * Math.PI) * item.bend;
            const shine = Math.sin(part * Math.PI) * (.7 + .3 * Math.sin(item.age * 24 + item.spin * 6));
            const reach = item.radius * (.55 + shine * .8);
            pen.setTransform(scale, 0, 0, scale, (item.fromX + (item.toX - item.fromX) * moved + side) * scale, (item.fromY + (item.toY - item.fromY) * moved) * scale);
            pen.rotate(item.spin * .25);
            pen.fillStyle = item.color;
            pen.globalAlpha = Math.max(0, shine) * .07;
            pen.beginPath(); pen.arc(0, 0, reach * 2.1, 0, Math.PI * 2); pen.fill();
            pen.globalAlpha = Math.max(0, shine);
            pen.beginPath();
            for (let point = 0; point < 8; point += 1) {
                const far = point % 2 ? reach * .24 : reach * 1.45, angle = point * Math.PI / 4;
                pen.lineTo(Math.cos(angle) * far, Math.sin(angle) * far);
            }
            pen.fill();
        });
        pen.setTransform(1, 0, 0, 1, 0, 0);
        pen.globalAlpha = 1;
    }

    // Where the butterfly wants to be, as the middle of its box in the window.
    function goal(time) {
        if (writing) return [writing.x, writing.sign.element.getBoundingClientRect().top - butterfly.offsetHeight * .34];
        const width = document.documentElement.clientWidth, height = window.innerHeight;
        const mirrored = isMirrored();
        const wide = butterfly.offsetWidth;
        // Rest in the middle of the empty space beside the content, always completely inside the window.
        const edge = clamp((width - 1100) / 4, wide * .62 + 14, wide * 1.3);
        const end = Math.max(1, document.documentElement.scrollHeight - height);
        // Each screen has its own side, so the butterfly always finishes the crossing even if the page stops.
        const stop = Math.floor(window.scrollY / (height * .9) + .55);
        const small = width < 760;
        let goalX = stop === 0 && hero ? width * (small ? .8 : .74) : stop % 2 ? edge : width - edge;
        if (mirrored) goalX = width - goalX;
        const goalY = stop === 0 && hero && small ? height * .7 : height * (.42 + .22 * clamp(window.scrollY / end, 0, 1));
        // Slow waves of different lengths never repeat exactly, so the hovering looks like drifting in the air.
        return [
            goalX + Math.sin(time * .53) * 7 + Math.sin(time * .91 + 1.3) * 4,
            goalY + Math.sin(time * .67 + .6) * 12 + Math.sin(time * 1.13) * 5
        ];
    }

    // One small step of flight: steer toward the goal, slow down before it, and never change speed suddenly.
    function fly(step, time) {
        const [goalX, goalY] = goal(time);
        const awayX = goalX - x, awayY = goalY - y;
        const away = Math.hypot(awayX, awayY) || 1;
        const cruise = Math.min(clamp(window.innerWidth * .5, 260, 640) * (writing ? 1.45 : 1), away * (writing ? 2 : 1));
        const grip = writing ? 5.4 : 3.4;
        const far = clamp(away / 260, 0, writing ? .6 : 1);
        // On a long flight it rises and dips instead of following a straight line.
        const flutter = Math.sin(time * 5.1) * 85 * far + Math.sin(time * 2.3 + 1) * 70 * far;
        vx += (awayX / away * cruise - vx) * grip * step;
        vy += (awayY / away * cruise + flutter - vy) * grip * step;
        x += vx * step;
        y += vy * step;

        const wanted = clamp(Math.hypot(vx, vy) / 380 + Math.max(0, -vy) / 500, 0, 1);
        effort += (wanted - effort) * (wanted > effort ? 5 : 1.6) * step;
        // Between flights the wings open and close slowly, with short rests.
        const rest = .55 + .45 * Math.sin(time * .8);
        wing += (Math.PI * 2) * (.55 + rest * .5 * (1 - effort) + effort * 3.1) * step;

        if (Math.abs(vx) > 45) facing = vx > 0 ? -1 : 1;
        turn += (facing - turn) * 4.2 * step;
        tilt += (clamp(vy / 13, -16, 24) + effort * 9 - tilt) * 3.4 * step;
        size += (1 + boost * clamp(1 - window.scrollY / (window.innerHeight * .8), 0, 1) - size) * 2.4 * step;
    }

    function frame(now) {
        const passed = Math.min(now - lastTime, 60) / 1000;
        lastTime = now;
        // The moving page is like wind: it lifts the butterfly, which then flies back down.
        const scrolled = clamp(window.scrollY - lastScroll, -140, 140);
        lastScroll = window.scrollY;
        if (x === undefined) [x, y] = goal(now / 1000);
        vy = clamp(vy - scrolled * .9, -380, 380);
        write(passed);
        const steps = Math.max(1, Math.round(passed * 120));
        for (let index = 0; index < steps; index += 1) fly(passed / steps, now / 1000);
        const half = butterfly.offsetWidth * size * .6 + 4;
        x = clamp(x, half, document.documentElement.clientWidth - half);
        y = clamp(y, window.innerHeight * .13, window.innerHeight * .9);
        drawGlitter(passed, scrolled);

        // Wings close fast and open more slowly. The body rises a moment after each beat.
        const phase = wing + Math.sin(wing) * .38;
        const beat = (1 - Math.cos(phase)) / 2;
        const reach = 34 + effort * 34;
        near.style.transform = `rotate3d(.69,.73,0,${(beat * reach - effort * 5).toFixed(2)}deg)`;
        far.style.transform = `rotate3d(.69,.73,0,${(effort * 4 - beat * reach * .82).toFixed(2)}deg)`;
        body.style.transform = `rotate(${(Math.sin(phase - .9) * (1 + effort * 1.8)).toFixed(2)}deg)`;
        const lift = Math.sin(phase - .7) * (1.2 + effort * 4.5);

        butterfly.classList.toggle('on-dark', Array.from(darkAreas).some(area => {
            const box = area.getBoundingClientRect();
            return x > box.left && x < box.right && y > box.top && y < box.bottom;
        }));
        butterfly.style.transform = `translate3d(${(x - butterfly.offsetWidth / 2).toFixed(2)}px,${(y - butterfly.offsetHeight / 2 + lift).toFixed(2)}px,0) scale(${(turn * size).toFixed(4)},${size.toFixed(4)}) rotate(${(-tilt).toFixed(2)}deg)`;
        requestAnimationFrame(frame);
    }

    Promise.all(parts.map(image => image.decode())).then(() => {
        butterfly.classList.add('is-ready');
        signs.forEach(sign => sign.element.classList.add('butterfly-sign'));
        lastTime = performance.now();
        lastScroll = window.scrollY;
        requestAnimationFrame(frame);
    }).catch(() => butterfly.remove());
}
if (!window.matchMedia('(prefers-reduced-motion: reduce)').matches) initButterfly();
