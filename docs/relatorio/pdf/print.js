const { chromium } = require('playwright');
(async () => {
  const [, , input, output] = process.argv;
  const browser = await chromium.launch();
  const page = await browser.newPage();
  await page.goto('file://' + input, { waitUntil: 'load' });
  await page.emulateMedia({ media: 'print' });
  await page.setViewportSize({ width: 658, height: 900 }); // largura útil A4 (174 mm) em px
  await page.evaluate(() => { for (const pre of document.querySelectorAll('pre')) {
    let fs = parseFloat(getComputedStyle(pre).fontSize);
    while (pre.scrollWidth > pre.clientWidth + 1 && fs > 4) { fs -= 0.25; pre.style.fontSize = fs + 'px'; } } });
  await page.pdf({
    path: output, format: 'A4', preferCSSPageSize: true, printBackground: true,
    displayHeaderFooter: true,
    headerTemplate: '<div></div>',
    footerTemplate: '<div style="width:100%;font-size:8pt;color:#777;font-family:Liberation Sans,sans-serif;padding:0 18mm;display:flex;justify-content:space-between"><span>Geração Procedural de Labirintos — IA para Jogos 2026</span><span><span class="pageNumber"></span> / <span class="totalPages"></span></span></div>',
  });
  await browser.close();
})();
