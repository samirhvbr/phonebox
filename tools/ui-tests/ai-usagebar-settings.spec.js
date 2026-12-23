// Settings › General › AI quotas & CodexBar › Read accounts from ai-usagebar (this fork, docs/FORK-NOTES.md): the switch
// and the CLI's path are saved, and what the shared list names beyond PhoneBox's own checkboxes ("claude@work") stays in it.
const { test, expect } = require('@playwright/test');

async function seed(page, codexBar, language = 'en') {
  await page.goto('/panel/style.css');
  await page.evaluate((c) => localStorage.setItem('pb-demo-config', JSON.stringify(c)), {
    display: { language, theme: 'default' },
    pages: [],
    codexBar,
  });
  await page.goto('/settings/#general');
}

/** Presses Save and returns the settings the page sent. */
async function save(page) {
  await page.evaluate(() => {
    const original = window.fetch;
    window.__savedBodies = [];
    window.fetch = (url, options) => {
      if (String(url).includes('/api/settings') && options?.method === 'PUT') window.__savedBodies.push(options.body);
      return original(url, options);
    };
  });
  await page.locator('#save').click();
  await expect(page.locator('#toast')).toHaveText(/^Saved/);
  return JSON.parse((await page.evaluate(() => window.__savedBodies))[0]);
}

const box = (page) => page.locator('input[data-bind="codexBar.aiUsageBar"]');
const path = (page) => page.locator('input[data-bind="codexBar.aiUsageBarPath"]');

test('the switch is off by default, and it is saved with the path of the CLI', async ({ page }) => {
  await seed(page, { providers: ['claude', 'codex'] });
  await expect(box(page)).not.toBeChecked();
  await expect(path(page)).toHaveValue('');

  await box(page).check();
  await path(page).fill('/opt/tools/ai-usagebar');
  const saved = await save(page);
  expect(saved.codexBar.aiUsageBar).toBe(true);
  expect(saved.codexBar.aiUsageBarPath).toBe('/opt/tools/ai-usagebar');
  expect(saved.codexBar.providers).toEqual(['claude', 'codex']);
});

test('ticking a provider keeps the named accounts of the shared list', async ({ page }) => {
  await seed(page, { aiUsageBar: true, providers: ['claude@work', 'codex', 'supergrok'] });
  await page.locator('#cb_minimax').check();
  await page.locator('#cb_codex').uncheck();
  expect((await save(page)).codexBar.providers).toEqual(['minimax', 'claude@work', 'supergrok']);
});

test('the option is translated', async ({ page }) => {
  await seed(page, { providers: ['claude'] }, 'pt-BR');
  await expect(page.locator('[data-i18n="s.usagebar.enabled"]')).toHaveText('Ler contas do ai-usagebar');
  await expect(page.locator('[data-i18n="s.usagebar.hint"]')).toHaveText(/^Usa o relatório do CLI instalado/);
  await expect(path(page)).toHaveAttribute('aria-label', 'Caminho do executável do ai-usagebar');
});
