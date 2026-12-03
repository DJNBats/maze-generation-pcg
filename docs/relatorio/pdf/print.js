// Imprime o HTML do relatório em PDF (A4) com o Chromium do Playwright.
// Uso: node print.js entrada.html saida.pdf
const { chromium } = require('playwright');

(async () => {
  const [, , input, output] = process.argv;
  const browser = await chromium.launch();
  const page = await browser.newPage();
  await page.goto('file://' + input, { waitUntil: 'load' });
  await page.emulateMedia({ media: 'print' });
  await page.setViewportSize({ width: 605, height: 900 }); // largura útil A4 (160 mm) em px
  // blocos de código e equações largos: reduz a letra até caberem na largura da página
  await page.evaluate(() => {
    for (const el of document.querySelectorAll('pre, .eq-corpo')) {
      let fs = parseFloat(getComputedStyle(el).fontSize);
      while (el.scrollWidth > el.clientWidth + 1 && fs > 6) { fs -= 0.25; el.style.fontSize = fs + 'px'; }
    }
  });
  await page.pdf({ path: output, format: 'A4', preferCSSPageSize: true, printBackground: true,
                   displayHeaderFooter: false, outline: true, tagged: true });
  await browser.close();
})();
