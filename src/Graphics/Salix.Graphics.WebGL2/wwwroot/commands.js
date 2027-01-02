export function createBuffer(c) { return c.add(c.gl.createBuffer()); }
export function deleteBuffer(c, id) { c.gl.deleteBuffer(c.remove(id)); }
export function createVertexArray(c) { return c.add(c.gl.createVertexArray()); }
export function deleteVertexArray(c, id) { c.gl.deleteVertexArray(c.remove(id)); }
export function createTexture(c) { return c.add(c.gl.createTexture()); }
export function deleteTexture(c, id) { c.gl.deleteTexture(c.remove(id)); }
export function createSampler(c) { return c.add(c.gl.createSampler()); }
export function deleteSampler(c, id) { c.gl.deleteSampler(c.remove(id)); }
export function createFramebuffer(c) { return c.add(c.gl.createFramebuffer()); }
export function deleteFramebuffer(c, id) { c.gl.deleteFramebuffer(c.remove(id)); }
export function createRenderbuffer(c) { return c.add(c.gl.createRenderbuffer()); }
export function deleteRenderbuffer(c, id) { c.gl.deleteRenderbuffer(c.remove(id)); }
export function createProgram(c) { return c.add(c.gl.createProgram()); }
export function deleteProgram(c, id) {
    for (const location of c.locations.get(id) ?? []) c.objects.delete(location);
    c.locations.delete(id);
    c.gl.deleteProgram(c.remove(id));
}
export function createShader(c, type) { return c.add(c.gl.createShader(type)); }
export function deleteShader(c, id) { c.gl.deleteShader(c.remove(id)); }

export function bindBuffer(c, target, buffer) { c.gl.bindBuffer(target, c.objects.get(buffer)); }
export function bindBufferBase(c, target, index, buffer) { c.gl.bindBufferBase(target, index, c.objects.get(buffer)); }
export function bindVertexArray(c, array) { c.gl.bindVertexArray(c.objects.get(array)); }
export function enableVertexAttribArray(c, index) { c.gl.enableVertexAttribArray(index); }
export function vertexAttribDivisor(c, index, divisor) { c.gl.vertexAttribDivisor(index, divisor); }
export function vertexAttribPointer(c, index, size, type, normalized, stride, offset) { c.gl.vertexAttribPointer(index, size, type, normalized, stride, offset); }
export function bindTexture(c, target, texture) { c.gl.bindTexture(target, c.objects.get(texture)); }
export function bindSampler(c, unit, sampler) { c.gl.bindSampler(unit, c.objects.get(sampler)); }
export function bindFramebuffer(c, target, framebuffer) { c.gl.bindFramebuffer(target, c.objects.get(framebuffer)); }
export function framebufferTexture2D(c, target, attachment, textureTarget, texture, level) { c.gl.framebufferTexture2D(target, attachment, textureTarget, c.objects.get(texture), level); }
export function checkFramebufferStatus(c, target) { return c.gl.checkFramebufferStatus(target); }
export function bindRenderbuffer(c, target, renderbuffer) { c.gl.bindRenderbuffer(target, c.objects.get(renderbuffer)); }
export function framebufferRenderbuffer(c, target, attachment, renderbufferTarget, renderbuffer) { c.gl.framebufferRenderbuffer(target, attachment, renderbufferTarget, c.objects.get(renderbuffer)); }
export function renderbufferStorageMultisample(c, target, samples, format, width, height) { c.gl.renderbufferStorageMultisample(target, samples, format, width, height); }
export function getRenderbufferParameter(c, target, property) { return c.gl.getRenderbufferParameter(target, property); }
export function readBuffer(c, buffer) { c.gl.readBuffer(buffer); }
export function blitFramebuffer(c, srcX0, srcY0, srcX1, srcY1, dstX0, dstY0, dstX1, dstY1, mask, filter) { c.gl.blitFramebuffer(srcX0, srcY0, srcX1, srcY1, dstX0, dstY0, dstX1, dstY1, mask, filter); }
export function drawArrays(c, mode, first, count) { c.gl.drawArrays(mode, first, count); }
export function drawArraysInstanced(c, mode, first, count, instances) { c.gl.drawArraysInstanced(mode, first, count, instances); }
export function drawElements(c, mode, count, type, offset) { c.gl.drawElements(mode, count, type, offset); }
export function drawElementsInstanced(c, mode, count, type, offset, instances) { c.gl.drawElementsInstanced(mode, count, type, offset, instances); }

export function compileShader(c, shader) { c.gl.compileShader(c.objects.get(shader)); }
export function attachShader(c, program, shader) { c.gl.attachShader(c.objects.get(program), c.objects.get(shader)); }
export function detachShader(c, program, shader) { c.gl.detachShader(c.objects.get(program), c.objects.get(shader)); }
export function linkProgram(c, program) { c.gl.linkProgram(c.objects.get(program)); }
export function useProgram(c, program) { c.gl.useProgram(c.objects.get(program)); }
export function uniformBlockBinding(c, program, block, binding) { c.gl.uniformBlockBinding(c.objects.get(program), block, binding); }
export function getUniformBlockIndex(c, program, name) { return c.gl.getUniformBlockIndex(c.objects.get(program), name) | 0; }
export function getShaderInfoLog(c, shader) { return c.gl.getShaderInfoLog(c.objects.get(shader)); }
export function getProgramInfoLog(c, program) { return c.gl.getProgramInfoLog(c.objects.get(program)); }
export function uniform1i(c, location, value) { c.gl.uniform1i(c.objects.get(location), value); }
export function uniform1f(c, location, value) { c.gl.uniform1f(c.objects.get(location), value); }
export function getShaderParameter(c, shader, property) { return Number(c.gl.getShaderParameter(c.objects.get(shader), property)); }
export function getProgramParameter(c, program, property) { return Number(c.gl.getProgramParameter(c.objects.get(program), property)); }

export function clearColor(c, red, green, blue, alpha) { c.gl.clearColor(red, green, blue, alpha); }
export function clear(c, mask) { c.gl.clear(mask); }
export function viewport(c, x, y, width, height) { c.gl.viewport(x, y, width, height); }
export function scissor(c, x, y, width, height) { c.gl.scissor(x, y, width, height); }
export function activeTexture(c, unit) { c.gl.activeTexture(unit); }
export function depthFunc(c, func) { c.gl.depthFunc(func); }
export function depthMask(c, enabled) { c.gl.depthMask(enabled); }
export function cullFace(c, face) { c.gl.cullFace(face); }
export function frontFace(c, direction) { c.gl.frontFace(direction); }
export function stencilFuncSeparate(c, face, func, reference, mask) { c.gl.stencilFuncSeparate(face, func, reference, mask); }
export function stencilOpSeparate(c, face, fail, depthFail, pass) { c.gl.stencilOpSeparate(face, fail, depthFail, pass); }
export function stencilMaskSeparate(c, face, mask) { c.gl.stencilMaskSeparate(face, mask); }
export function stencilMask(c, mask) { c.gl.stencilMask(mask); }
export function enable(c, cap) { c.gl.enable(cap); }
export function disable(c, cap) { c.gl.disable(cap); }
export function blendFuncSeparate(c, srcRgb, dstRgb, srcAlpha, dstAlpha) { c.gl.blendFuncSeparate(srcRgb, dstRgb, srcAlpha, dstAlpha); }
export function blendEquationSeparate(c, rgb, alpha) { c.gl.blendEquationSeparate(rgb, alpha); }
export function getError(c) { return c.gl.getError(); }
export function isContextLost(c) { return c.gl.isContextLost(); }
export function pixelStorei(c, parameter, value) { c.gl.pixelStorei(parameter, value); }
export function texParameteri(c, target, name, value) { c.gl.texParameteri(target, name, value); }
export function samplerParameteri(c, sampler, name, value) { c.gl.samplerParameteri(c.objects.get(sampler), name, value); }
export function samplerParameterf(c, sampler, name, value) { c.gl.samplerParameterf(c.objects.get(sampler), name, value); }
export function clearBufferfi(c, buffer, index, depth, stencil) { c.gl.clearBufferfi(buffer, index, depth, stencil); }
export function clearBufferfv(c, buffer, index, values) { c.gl.clearBufferfv(buffer, index, c.runtime.localHeapViewF32(), values >>> 2); }
export function getParameter(c, name) { return c.gl.getParameter(name); }
export function supportsSampleCount(c, target, format, samples) { return c.gl.getInternalformatParameter(target, format, c.gl.SAMPLES).includes(samples); }

export function enableiOES(c, cap, index) { c.indexed.enableiOES(cap, index); }
export function disableiOES(c, cap, index) { c.indexed.disableiOES(cap, index); }
export function blendFuncSeparateiOES(c, index, srcRgb, dstRgb, srcAlpha, dstAlpha) { c.indexed.blendFuncSeparateiOES(index, srcRgb, dstRgb, srcAlpha, dstAlpha); }
export function blendEquationSeparateiOES(c, index, rgb, alpha) { c.indexed.blendEquationSeparateiOES(index, rgb, alpha); }
