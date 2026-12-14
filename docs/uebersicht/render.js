const { chromium } = require('playwright');
(async () => {
  const [,, input, out, png] = process.argv;
  const browser = await chromium.launch();
  const page = await browser.newPage();
  await page.goto('file://' + input);
  await page.evaluate(() => document.fonts.ready);
  // Überlauf je Seite prüfen
  const over = await page.evaluate(() => [...document.querySelectorAll('.page')].map(p => p.scrollHeight - p.clientHeight));
  console.log('Überlauf je Seite (px):', over.join(', '));
  const free = await page.evaluate(() => [...document.querySelectorAll(".page")].map(p => { const f = p.querySelector("footer"); const prev = f.previousElementSibling; return Math.round(f.getBoundingClientRect().top - prev.getBoundingClientRect().bottom); })); console.log("Freiraum vor Fußzeile (px):", free.join(", "));
  await page.pdf({ path: out, format: 'A4', printBackground: true, preferCSSPageSize: true });
  if (png) { await page.setViewportSize({ width: 794, height: 1123 * 2 }); await page.screenshot({ path: png, fullPage: true }); }
  await browser.close();
})();
