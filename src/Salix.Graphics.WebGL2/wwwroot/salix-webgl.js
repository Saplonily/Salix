export * from './commands.js';

export function createContext(canvasId, runtime) {
    const canvas = document.getElementById(canvasId);
    const gl = canvas.getContext('webgl2', { alpha: false, antialias: false, depth: false, stencil: false });
    if (!gl || gl.isContextLost()) return null;
    const anisotropic = gl.getExtension('EXT_texture_filter_anisotropic');
    const indexed = gl.getExtension('OES_draw_buffers_indexed');
    const objects = new Map([[0, null]]);
    let next = 1;
    return {
        gl, runtime, objects, indexed, locations: new Map(),
        anisotropy: anisotropic ? gl.getParameter(anisotropic.MAX_TEXTURE_MAX_ANISOTROPY_EXT) : 1,
        floatLinear: !!gl.getExtension('OES_texture_float_linear'),
        floatColor: !!gl.getExtension('EXT_color_buffer_float'),
        floatBlend: !!gl.getExtension('EXT_float_blend'),
        depthClamp: !!gl.getExtension('EXT_depth_clamp'),
        independentBlend: !!indexed,
        add(object) {
            if (!object) return 0;
            const id = next++;
            objects.set(id, object);
            return id;
        },
        remove(id) {
            const object = objects.get(id);
            objects.delete(id);
            return object;
        }
    };
}

export function matchesSurface({ gl }, width, height) {
    const attributes = gl.getContextAttributes();
    return gl.drawingBufferWidth === width && gl.drawingBufferHeight === height &&
        !attributes.alpha && !attributes.antialias && gl.getFramebufferAttachmentParameter(
            gl.DRAW_FRAMEBUFFER, gl.BACK, gl.FRAMEBUFFER_ATTACHMENT_COLOR_ENCODING) === gl.LINEAR;
}

export function shaderSource(c, shader, source) { c.gl.shaderSource(c.objects.get(shader), source); }

export function getUniformLocation(c, program, name) {
    const location = c.gl.getUniformLocation(c.objects.get(program), name);
    if (!location) return -1;
    const id = c.add(location);
    if (!c.locations.has(program)) c.locations.set(program, []);
    c.locations.get(program).push(id);
    return id;
}

export function drawBuffers(c, pointer, length) {
    const start = pointer >>> 2;
    c.gl.drawBuffers(c.runtime.localHeapViewU32().subarray(start, start + length));
}

// Reacquire views on each synchronous call: growing WASM memory invalidates the previous buffer.
export function bufferData({ gl, runtime }, target, size, pointer, usage) {
    if (pointer && size) gl.bufferData(target, runtime.localHeapViewU8(), usage, pointer >>> 0, size);
    else gl.bufferData(target, size, usage);
}

export function bufferSubData({ gl, runtime }, target, offset, size, pointer) {
    if (size) gl.bufferSubData(target, offset, runtime.localHeapViewU8(), pointer >>> 0, size);
}

function upload({ gl, runtime }, pointer, pixels, type, count) {
    if (!pointer) return null;
    const start = pointer >>> 0;
    const channels = pixels === gl.RGBA ? 4 : pixels === gl.RGB ? 3 : pixels === gl.RG ? 2 : 1;
    const length = count * channels;
    const heap = runtime.localHeapViewU8();
    if (type === gl.UNSIGNED_BYTE) return heap.subarray(start, start + length);
    const View = type === gl.FLOAT ? Float32Array : Uint32Array;
    // The public byte span may start at an unaligned offset.
    if (start % 4) return new View(heap.slice(start, start + length * 4).buffer);
    return new View(heap.buffer, start, length);
}

export function texImage2D(c, target, level, format, width, height, border, pixels, type, pointer) {
    c.gl.texImage2D(target, level, format, width, height, border, pixels, type, upload(c, pointer, pixels, type, width * height));
}

export function texImage3D(c, target, level, format, width, height, depth, border, pixels, type, pointer) {
    c.gl.texImage3D(target, level, format, width, height, depth, border, pixels, type, upload(c, pointer, pixels, type, width * height * depth));
}

export function texSubImage2D(c, target, level, x, y, width, height, pixels, type, pointer) {
    c.gl.texSubImage2D(target, level, x, y, width, height, pixels, type, upload(c, pointer, pixels, type, width * height));
}

export function texSubImage3D(c, target, level, x, y, z, width, height, depth, pixels, type, pointer) {
    c.gl.texSubImage3D(target, level, x, y, z, width, height, depth, pixels, type, upload(c, pointer, pixels, type, width * height * depth));
}

export function readPixels({ gl, runtime }, x, y, width, height, format, type, pointer) {
    gl.readPixels(x, y, width, height, format, type, runtime.localHeapViewU8(), pointer >>> 0);
}
