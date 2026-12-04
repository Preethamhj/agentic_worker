const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");

const source = fs.readFileSync(
    path.join(__dirname, "..", "..", "src", "Jarvis.UI", "Browser", "BrowserObservationScripts.cs"),
    "utf8");
const script = source.split('public static readonly string Capture = """')[1]
    .split('""".Replace')[0]
    .replace("__JARVIS_SELECTOR__", JSON.stringify("a[href]"));

class Anchor {
    constructor(href) {
        this.href = href;
        this.tagName = "A";
        this.innerText = "Open";
        this.textContent = "Open";
        this.parentElement = null;
    }

    hasAttribute(name) { return name === "href"; }
    getAttribute() { return null; }
    getBoundingClientRect() { return { width: 10, height: 10 }; }
}

global.HTMLAnchorElement = Anchor;
global.MutationObserver = class { observe() {} };
global.location = { href: "https://example.test/" };
global.window = {
    getComputedStyle: () => ({ visibility: "visible", display: "block", opacity: "1" })
};

function capture(href) {
    const anchor = new Anchor(href);
    global.document = {
        documentElement: {},
        querySelectorAll: () => [anchor],
        body: { innerText: "Page" },
        title: "Page"
    };
    global.window.__jarvisObservationState = undefined;
    return eval(script);
}

const prefix = "https://example.test/";
for (const length of [1999, 2000, 2001, 8192, 8193]) {
    const original = prefix + "a".repeat(length - prefix.length);
    const result = capture(original);
    if (length <= 8192) {
        assert.equal(result.elements[0].attributes.href, original);
        assert.equal(result.isTruncated, false);
    } else {
        assert.equal(result.elements[0].attributes.href, undefined);
        assert.equal(result.isTruncated, true);
    }
}
console.log("Browser observation link-target regression: 5 passed.");
