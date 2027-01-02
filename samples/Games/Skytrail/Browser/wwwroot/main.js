import { dotnet } from './_framework/dotnet.js';

const status = document.getElementById('status');
const message = status.querySelector('p');
try {
    if (navigator.maxTouchPoints > 0) dotnet.withApplicationArguments('--touch');
    const runtime = await dotnet.create();
    status.hidden = true;
    document.getElementById('game').focus();
    const code = await runtime.runMain();
    message.textContent = code === 0 ? '游戏已退出。' : `游戏异常退出（${code}）。`;
} catch (error) {
    message.textContent = '无法运行 Skytrail，请检查浏览器的 WebGL 2 支持和控制台信息。';
    console.error(error);
}
status.querySelector('a').hidden = false;
status.hidden = false;
