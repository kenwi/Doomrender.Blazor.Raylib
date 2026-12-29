document.addEventListener("keydown", event => {
    if (event.ctrlKey && ["KeyS", "KeyO"].includes(event.code) &&
        document.activeElement?.matches(".rayforge-canvas")) event.preventDefault();
});

const mapPrefix = "doomrender:map:";

export function names() {
    const result = [];
    for (let i = 0; i < localStorage.length; i++) {
        const key = localStorage.key(i);
        if (key?.startsWith(mapPrefix)) result.push(key.slice(mapPrefix.length));
    }
    return result;
}

export function read(name) {
    return localStorage.getItem(mapPrefix + name);
}

export function write(name, json) {
    localStorage.setItem(mapPrefix + name, json);
}

export function save(json) {
    const link = document.createElement("a");
    link.href = URL.createObjectURL(new Blob([json], { type: "application/json" }));
    link.download = "map.json";
    try {
        link.click();
    } finally {
        setTimeout(() => URL.revokeObjectURL(link.href), 1000);
    }
}

export function loadWad() {
    const picker = document.createElement("input");
    picker.type = "file";
    picker.accept = ".wad,.WAD,application/octet-stream";
    picker.hidden = true;
    document.body.appendChild(picker);
    return new Promise(resolve => {
        picker.oncancel = () => resolve(null);
        picker.onchange = async () => {
            const file = picker.files[0];
            if (!file) {
                resolve(null);
                return;
            }
            const bytes = new Uint8Array(await file.arrayBuffer());
            resolve({ name: file.name, bytes });
        };
        if (picker.showPicker) picker.showPicker();
        else picker.click();
    }).finally(() => {
        picker.remove();
        document.querySelector(".rayforge-canvas")?.focus();
    });
}

export function load() {
    const picker = document.createElement("input");
    picker.type = "file";
    picker.accept = ".json,application/json";
    picker.hidden = true;
    document.body.appendChild(picker);
    return new Promise(resolve => {
        picker.oncancel = () => resolve(null);
        picker.onchange = () => resolve(picker.files[0]?.text() ?? null);
        if (picker.showPicker) picker.showPicker();
        else picker.click();
    }).finally(() => {
        picker.remove();
        document.querySelector(".rayforge-canvas")?.focus();
    });
}

