/* Formulas with KaTeX 0.16.11 (assets/katex, MIT licence), rendered offline - nothing is fetched.
   In a page: $$ ... $$ is a formula on its own line (put it in <div class="math">), \( ... \) is inline.
   Load after katex.min.js and contrib/auto-render.min.js. */
(function () {
  if (!window.renderMathInElement) return;
  renderMathInElement(document.querySelector('main') || document.body, {
    delimiters: [
      { left: '$$', right: '$$', display: true },
      { left: '\\(', right: '\\)', display: false }
    ],
    ignoredTags: ['script', 'noscript', 'style', 'textarea', 'pre', 'code'],
    throwOnError: false
  });
})();
