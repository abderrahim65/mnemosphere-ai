import { test, expect } from '@playwright/test';

test.describe('Mnemosphere MVP E2E', () => {
  test('home page renders disclaimer and seeded public museum (R06)', async ({ page }) => {
    await page.goto('/');
    await expect(page.getByTestId('ai-disclaimer')).toBeVisible();
    await expect(page.getByText(/L'épopée d'Internet|De l'atelier typographique/i).first()).toBeVisible();
  });

  test('shared museum automatically falls back to 2D reading mode when WebGL is disabled (F10 / R08)', async ({ page }) => {
    await page.addInitScript(() => {
      const orig = HTMLCanvasElement.prototype.getContext;
      HTMLCanvasElement.prototype.getContext = function (type: string, ...args: unknown[]) {
        if (type === 'webgl' || type === 'webgl2' || type === 'experimental-webgl') return null;
        return orig.apply(this, [type, ...args] as Parameters<typeof orig>);
      };
    });

    await page.goto('/shared/demo-internet-2026');
    await expect(page.getByTestId('reading-mode-2d')).toBeVisible();
    await expect(page.getByText(/WebGL n'est pas disponible/i)).toBeVisible();
    await expect(page.getByTestId('ai-disclaimer')).toBeVisible();
    await expect(page.getByText('ARPANET')).toBeVisible();
  });

  test('revoked or unknown share token shows explicit error (R07)', async ({ page }) => {
    await page.goto('/shared/token-revoque-inexistant');
    await expect(page.getByRole('alert')).toBeVisible();
  });
});
