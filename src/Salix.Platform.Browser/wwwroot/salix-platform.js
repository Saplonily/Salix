const kind = { focus: 0, key: 1, text: 2, mouse: 3, button: 4, buttonCancel: 5, wheel: 6,
    finger: 7, pen: 8, eraser: 9, move: 10, up: 11, cancel: 12 };

const keys = new Map(Object.entries({
    Backspace: 8, Tab: 9, Enter: 13, NumpadEnter: 13, Pause: 19, CapsLock: 20, Escape: 27,
    Space: 32, PageUp: 33, PageDown: 34, End: 35, Home: 36, ArrowLeft: 37, ArrowUp: 38,
    ArrowRight: 39, ArrowDown: 40, PrintScreen: 44, Insert: 45, Delete: 46,
    MetaLeft: 91, MetaRight: 92, ContextMenu: 93, NumpadMultiply: 106, NumpadAdd: 107,
    NumpadComma: 108, NumpadSubtract: 109, NumpadDecimal: 110, NumpadDivide: 111,
    NumLock: 144, ScrollLock: 145, ShiftLeft: 160, ShiftRight: 161, ControlLeft: 162,
    ControlRight: 163, AltLeft: 164, AltRight: 165, Semicolon: 186, Equal: 187, Comma: 188,
    Minus: 189, Period: 190, Slash: 191, Backquote: 192, BracketLeft: 219, Backslash: 220,
    BracketRight: 221, Quote: 222
}));
for (let i = 65; i <= 90; i++) keys.set('Key' + String.fromCharCode(i), i);
for (let i = 0; i < 10; i++) {
    keys.set('Digit' + i, 48 + i);
    keys.set('Numpad' + i, 96 + i);
}
for (let i = 1; i <= 24; i++) keys.set('F' + i, 111 + i);

export function attach(id, resize, state) {
    const canvas = document.getElementById(id);
    if (!(canvas instanceof HTMLCanvasElement)) return null;

    const controller = new AbortController();
    const { signal } = controller;
    const queue = { data: new Float64Array(6 * 64), start: 0, end: 0 };
    const contacts = new Set();
    let mouseId, buttons = 0;
    let visible, focused, width, height, scale, pageHidden = false;
    let mouseX, mouseY;

    function push(type, time, code, x = 0, y = 0, value = 0) {
        if (queue.end === queue.data.length) {
            const next = new Float64Array(queue.data.length * 2);
            next.set(queue.data);
            queue.data = next;
        }
        const data = queue.data;
        data[queue.end++] = type;
        data[queue.end++] = time;
        data[queue.end++] = code;
        data[queue.end++] = x;
        data[queue.end++] = y;
        data[queue.end++] = value;
    }

    function resetPointers() {
        for (const id of contacts) {
            if (canvas.hasPointerCapture(id)) canvas.releasePointerCapture(id);
        }
        if (mouseId !== undefined && canvas.hasPointerCapture(mouseId)) canvas.releasePointerCapture(mouseId);
        contacts.clear();
        buttons = 0;
        mouseId = mouseX = mouseY = undefined;
    }

    function suspendInput() {
        resetPointers();
        queue.start = queue.end = 0;
    }

    function measure() {
        const dpi = window.devicePixelRatio;
        const w = Math.round(canvas.clientWidth * dpi);
        const h = Math.round(canvas.clientHeight * dpi);
        if (width === w && height === h && scale === dpi) return;
        if (scale !== dpi) {
            matchMedia(`(resolution: ${dpi}dppx)`).addEventListener('change', measure, { once: true, signal });
        }
        width = w;
        height = h;
        scale = dpi;
        if (!width || !height) suspendInput();
        if (canvas.width !== w) canvas.width = w;
        if (canvas.height !== h) canvas.height = h;
        resize(w, h, dpi);
    }

    function updateState(event) {
        if (event?.type === 'pagehide') pageHidden = true;
        if (event?.type === 'pageshow') pageHidden = false;
        const showing = !pageHidden && !document.hidden;
        const active = showing && document.hasFocus() && document.activeElement === canvas;
        const closing = event?.type === 'pagehide' && !event.persisted;
        if (visible === showing && focused === active && !closing) return;
        if (!showing) suspendInput();
        if (showing && active !== focused) {
            if (!active) resetPointers();
            push(kind.focus, performance.now(), +active);
        }
        visible = showing;
        focused = active;
        state(visible, focused, closing);
    }

    function key(event) {
        if (!focused || !width || !height || event.isComposing) return;
        const down = event.type === 'keydown';
        const code = keys.get(event.code);
        if (code) push(kind.key, event.timeStamp, code, 0, 0, down ? (event.repeat ? 2 : 1) : 0);
        if (!down || event.metaKey || ((event.ctrlKey || event.altKey) && !event.getModifierState('AltGraph'))) return;
        const rune = event.key.codePointAt(0);
        if (rune >= 32 && rune !== 127 && !(rune >= 0xd800 && rune <= 0xdfff) && event.key === String.fromCodePoint(rune)) {
            push(kind.text, event.timeStamp, rune);
        }
        if (code === 32 || (code >= 33 && code <= 40)) event.preventDefault();
    }

    function sample(event, rect) {
        const x = (event.clientX - rect.left) * width / rect.width;
        const y = (event.clientY - rect.top) * height / rect.height;
        const time = event.timeStamp;
        if (event.pointerType === 'mouse' || event.type === 'wheel') {
            if (mouseX !== x || mouseY !== y) {
                push(kind.mouse, time, 0, x, y);
                mouseX = x;
                mouseY = y;
            }
            if (event.type === 'wheel') {
                const unit = event.deltaMode === 1 ? 1 / 3 : event.deltaMode === 2 ? 1 : 1 / 100;
                push(kind.wheel, time, 0, event.deltaX * unit, -event.deltaY * unit);
                return;
            }
            // Chorded buttons change on pointermove. DOM swaps middle and right in the buttons mask.
            const button = event.button;
            if (button < 0 || button > 4) return;
            const bit = 1 << button;
            const mask = button === 1 ? 4 : button === 2 ? 2 : bit;
            const down = (event.buttons & mask) !== 0;
            if (down === ((buttons & bit) !== 0)) return;
            buttons ^= bit;
            mouseId = buttons ? event.pointerId : undefined;
            push(kind.button, time, button, 0, 0, +down);
            return;
        }
        const pointer = event.pointerId;
        if (event.type === 'pointerdown') {
            contacts.add(pointer);
            const tool = event.pointerType === 'pen' ? (event.button === 5 ? kind.eraser : kind.pen) : kind.finger;
            push(tool, time, pointer, x, y, event.pressure);
        } else if (contacts.has(pointer)) {
            const up = event.type === 'pointerup';
            push(up ? kind.up : kind.move, time, pointer, x, y, event.pressure);
            if (up) contacts.delete(pointer);
        }
    }

    function pointer(event) {
        if (!visible || !width || !height) return;
        if (event.type === 'pointerdown') canvas.focus({ preventScroll: true });
        if (!focused) return;
        if (event.type === 'pointerdown') canvas.setPointerCapture(event.pointerId);
        if (event.type === 'wheel') event.preventDefault();
        const rect = canvas.getBoundingClientRect();
        if (!rect.width || !rect.height) return;
        const history = event.type === 'pointermove' && event.button === -1 && event.getCoalescedEvents?.();
        if (history?.length) {
            for (const point of history) sample(point, rect);
        } else {
            sample(event, rect);
        }
    }

    function cancel(event) {
        if (event.pointerType === 'mouse') {
            for (let i = 0; i < 5; i++) {
                if (buttons & (1 << i)) push(kind.buttonCancel, event.timeStamp, i);
            }
            mouseId = undefined;
            buttons = 0;
        } else if (contacts.delete(event.pointerId)) {
            push(kind.cancel, event.timeStamp, event.pointerId);
        }
    }

    for (const type of ['focus', 'blur', 'pageshow', 'pagehide']) window.addEventListener(type, updateState, { signal });
    document.addEventListener('visibilitychange', updateState, { signal });
    for (const type of ['focus', 'blur']) canvas.addEventListener(type, updateState, { signal });
    for (const type of ['keydown', 'keyup']) canvas.addEventListener(type, key, { signal });
    for (const type of ['pointerdown', 'pointermove', 'pointerup', 'wheel']) canvas.addEventListener(type, pointer, { signal });
    for (const type of ['pointercancel', 'lostpointercapture']) canvas.addEventListener(type, cancel, { signal });
    canvas.addEventListener('contextmenu', event => event.preventDefault(), { signal });
    const observer = new ResizeObserver(measure);
    observer.observe(canvas);
    measure();
    updateState();
    return { queue, controller, observer, resetPointers };
}

export function readEvents({ queue }, buffer) {
    const length = Math.min(queue.end - queue.start, buffer.length);
    if (length) {
        buffer.set(queue.data.subarray(queue.start, queue.start + length));
        queue.start += length;
        if (queue.start === queue.end) queue.start = queue.end = 0;
    }
    return length;
}

export function detach({ controller, observer, resetPointers }) {
    controller.abort();
    observer.disconnect();
    resetPointers();
}
