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
        await press("Control+s");
        const file = path.join(out, name);
        await (await saved).saveAs(file);
        return JSON.parse(await fs.readFile(file, "utf8"));
    };
    const load = async file => {
        const picker = page.waitForEvent("filechooser", { timeout: 5000 });
        await page.mouse.click(1010, 30, {delay:150});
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
        const before = await shot("editor");
        await page.mouse.click(920,30,{delay:150});
        await press("d");
        for (const [x,y] of [[300,200],[640,250],[520,330],[660,510],[300,480]])
            await page.mouse.click(x,y,{delay:150});
        await press("Enter");
        const drawn = await download("drawn.json");
        assert.equal(drawn.Sectors.length,1);
        assert.equal(drawn.Sectors[0].Loop.length,5);
        await press("Control+z");
        await press("Control+z");
        await press("f");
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
        assert.deepEqual(errors,[]);
        console.log("PASS  Browser edit, preview, capture, invalid import and JSON exchange");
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
