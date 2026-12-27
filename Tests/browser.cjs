// Optional end-to-end check against a running Blazor host.
const { chromium } = require("playwright-core");
const assert = require("node:assert/strict");
const fs = require("node:fs/promises");
const path = require("node:path");

async function test(browser) {
    const page = await browser.newPage({ viewport: { width: 1280, height: 720 } });
    const errors = [];
    page.on("pageerror", e => errors.push(e.message));
    page.on("console", m => {
        if (m.type() === "error") errors.push(m.text());
        if (m.type() === "error" || /running at|exception/i.test(m.text())) console.log(m.text());
    });
    const out = path.resolve(__dirname, "../artifacts");
    await fs.mkdir(out, { recursive: true });
    const shot = async name => {
        await page.waitForTimeout(400);
        return page.screenshot({ path: path.join(out, `${name}.png`) });
    };
    const press = async key => {
        await page.keyboard.press(key, { delay: 150 });
        await page.waitForTimeout(150);
    };
    const download = async name => {
        const saved = page.waitForEvent("download", { timeout: 5000 });
        await press("Control+Shift+s");
        const file = path.join(out, name);
        await (await saved).saveAs(file);
        return JSON.parse(await fs.readFile(file, "utf8"));
    };
    const load = async file => {
        await press("m");
        const picker = page.waitForEvent("filechooser", { timeout: 5000 });
        await page.mouse.click(380,200,{delay:150});
        await (await picker).setFiles(file);
        await page.waitForTimeout(500);
    };
    try {
        await page.goto(process.env.DOOMRENDER_URL || "http://127.0.0.1:5276");
        const canvas = page.locator("canvas.rayforge-canvas");
        await canvas.waitFor({timeout:10000});
        await page.waitForLoadState("networkidle");
        await canvas.focus();
        await page.waitForTimeout(1200);
        await shot("meridian-map");
        await press("r");
        await shot("meridian");
        await press("r");
        const saveAs = async name => {
            await page.mouse.click(1080,30,{delay:150});
            await page.keyboard.type(name,{delay:120});
            await press("Enter");
        };
        await saveAs("Meridian");
        await press("m");
        await page.mouse.click(570,337,{delay:150}); // Courtyard
        await saveAs("Yard");
        await press("m");
        await shot("library");
        await press("Escape");
        const counts = await page.evaluate(() => ["Meridian","Yard"].map(n =>
            JSON.parse(localStorage.getItem("doomrender:map:"+n))?.Sectors.length));
        assert.deepEqual(counts,[295,6]);
        await saveAs("Meridian");
        assert.equal(await page.evaluate(() =>
            JSON.parse(localStorage.getItem("doomrender:map:Meridian")).Sectors.length),295);
        await press("Escape");
        const before = await shot("editor");
        await page.mouse.click(920,30,{delay:150});
        await press("d");
        for (const [x,y] of [[300,200],[640,250],[520,330],[660,510],[300,480]])
            await page.mouse.click(x,y,{delay:150});
        await press("Enter");
        const drawn = await download("drawn.json");
        assert.equal(drawn.Sectors.length,1);
        assert.equal(drawn.Sectors[0].Loop.length,5);
        await press("F2"); // showcase
        await press("F2"); // courtyard
        await press("f");
        await page.mouse.click(752,30,{delay:150});
        const right = async () => {
            await page.waitForTimeout(250);
            return page.screenshot({clip:{x:800,y:80,width:450,height:560}});
        };
        const lit = await right();
        await press("l");
        assert(!lit.equals(await right()),"Lighting should affect the rendered scene");
        await press("l");
        await page.mouse.click(135,330,{delay:150});
        await page.mouse.click(625,242,{delay:150});
        const changed = await right();
        assert(!changed.equals(lit),"Sector brightness edit should immediately change preview");
        await shot("split");
        await press("Control+z");
        assert(lit.equals(await right()),"Undo restores preview");
        await page.mouse.move(307,331);
        await page.mouse.down();
        await page.waitForTimeout(150);
        await page.mouse.move(347,350,{steps:5});
        assert(!lit.equals(await right()),"Sprite drag updates 3D before release");
        await page.mouse.up();
        await page.waitForTimeout(200);
        await press("Control+z");
        assert(lit.equals(await right()),"One undo restores the entire drag");
        await page.mouse.move(220,310);
        await page.mouse.wheel(0,-240);
        await press("ArrowLeft");
        assert(lit.equals(await right()),"Map zoom and scrolling must not move camera");
        await page.mouse.move(1000,350);
        await press("ArrowRight");
        assert(!lit.equals(await right()),"Preview accepts camera input");
        await press("Home");
        await press("Tab");
        await press("r");
        const start = await shot("play");
        await page.keyboard.down("Shift");
        await page.keyboard.down("w");
        await page.waitForTimeout(650);
        await page.keyboard.up("w");
        await page.keyboard.up("Shift");
        assert(!start.equals(await shot("play-window")),"Player moves towards the window");
        await press("r");
        await press("b");
        await page.mouse.click(340, 360, {delay:150});
        await press("p");
        assert(!before.equals(await shot("window")), "Preview must change the canvas");
        await page.mouse.click(640,360);
        await page.waitForTimeout(300);
        assert(await page.evaluate(() => !!document.pointerLockElement), "Mouse capture");
        await page.keyboard.down("w");
        await page.waitForTimeout(1900);
        await page.keyboard.up("w");
        await page.keyboard.down("ArrowRight");
        await page.waitForTimeout(1750);
        await page.keyboard.up("ArrowRight");
        await shot("courtyard");
        await press("Home");
        await page.keyboard.down("ArrowRight");
        await page.waitForTimeout(900);
        await page.keyboard.up("ArrowRight");
        await shot("landing");
        await press("p");
        assert(await page.evaluate(() => !document.pointerLockElement), "Mouse released");
        const edited = await download("browser.json");
        assert.equal(edited.Sprites.length, 8);
        await load({name:"bad.json",mimeType:"application/json",buffer:Buffer.from("{}")});
        assert.deepEqual(await download("recovered.json"),edited);
        const source = process.env.DOOMRENDER_MAP_PATH || path.join(out,"browser.json");
        await load(source);
        assert.deepEqual(await download("roundtrip.json"),JSON.parse(await fs.readFile(source,"utf8")));
        await page.reload();
        await page.waitForLoadState("networkidle");
        await canvas.focus();
        await page.waitForTimeout(1200);
        await press("m");
        await page.mouse.click(570,380,{delay:150}); // first saved map
        assert.equal((await download("reopened.json")).Sectors.length,295);
        await press("m");
        await page.mouse.click(570,464,{delay:150}); // second saved map
        assert.equal((await download("reopened.json")).Sectors.length,6);
        assert.deepEqual(errors,[]);
        console.log("PASS  Browser edit, live split, lighting, play, flight, capture, invalid import and JSON exchange");
    } catch (error) {
        await shot("failure");
        console.log(await page.locator("body").innerText());
        throw error;
    }
}

(async () => {
    const browser = await chromium.launch({
        executablePath: process.env.CHROMIUM || "/usr/bin/chromium",
        args: ["--start-fullscreen", "--enable-unsafe-swiftshader"]
    });
    try { await test(browser); }
    finally { await browser.close(); }
})();
