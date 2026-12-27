import { requestPointerLock, releasePointerLock } from "./_content/Rayforge.Web/rayforge.js";

document.addEventListener("keydown", event => {
    if (event.key === "Tab" && !event.shiftKey && event.target.matches(".rayforge-canvas"))
        event.preventDefault();
});

// Request capture during the trusted click, not the next game frame.
function capture(event) {
    if (event.target.matches(".rayforge-canvas") && !document.pointerLockElement)
        requestPointerLock();
}

export function setPreview(active) {
    if (active) document.addEventListener("click", capture, true);
    else {
        document.removeEventListener("click", capture, true);
        releasePointerLock();
    }
}
