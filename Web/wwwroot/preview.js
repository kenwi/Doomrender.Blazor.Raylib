import { requestPointerLock, releasePointerLock } from "./_content/Rayforge.Web/rayforge.js";

document.addEventListener("keydown", event => {
    if (event.key === "Tab" && !event.shiftKey && event.target.matches(".rayforge-canvas"))
        event.preventDefault();
});

let faceEdit = false;

// Request capture during the trusted click, not the next game frame.
function capture(event) {
    if (faceEdit) return;
    if (event.target.matches(".rayforge-canvas") && !document.pointerLockElement)
        requestPointerLock();
}

export function setPreview(active) {
    if (active) document.addEventListener("click", capture, true);
    else {
        faceEdit = false;
        document.removeEventListener("click", capture, true);
        releasePointerLock();
    }
}

export function setFaceEdit(active) {
    faceEdit = !!active;
    if (faceEdit) releasePointerLock();
}
