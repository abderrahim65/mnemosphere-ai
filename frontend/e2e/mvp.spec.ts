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
      HTMLCanvasElement.prototype.getContext = function (
        this: HTMLCanvasElement,
        type: string,
        ...args: unknown[]
      ) {
        if (type === 'webgl' || type === 'webgl2' || type === 'experimental-webgl') {
          return null;
        }
        return orig.apply(this, [type, ...args] as Parameters<typeof orig>);
      } as typeof HTMLCanvasElement.prototype.getContext;
    });

    await page.goto('/shared/demo-internet-2026');
    await expect(page.getByTestId('reading-mode-2d')).toBeVisible();
    await expect(page.getByText(/WebGL n'est pas disponible/i)).toBeVisible();
    await expect(page.getByTestId('ai-disclaimer')).toBeVisible();
    await expect(page.getByRole('heading', { name: 'ARPANET', exact: true })).toBeVisible();

    // Verify local SVG exhibit images load cleanly (scroll lazy images into view first)
    const imgs = page.locator('img');
    const count = await imgs.count();
    expect(count).toBeGreaterThan(0);
    for (let i = 0; i < count; i++) {
      const img = imgs.nth(i);
      await img.scrollIntoViewIfNeeded();
      await expect(img).toHaveJSProperty('complete', true);
      const naturalWidth = await img.evaluate((el) => (el as HTMLImageElement).naturalWidth);
      expect(naturalWidth).toBeGreaterThan(0);
    }
  });

  test('revoked or unknown share token shows explicit error (R07)', async ({ page }) => {
    await page.goto('/shared/token-revoque-inexistant');
    await expect(page.getByRole('alert')).toBeVisible();
  });

  test('student full flow: login, generate with SignalR streaming, guide, feedback, library delete (F01-F04, F07, F08, F11, R02)', async ({ page }) => {
    const signalrFrames: string[] = [];
    page.on('websocket', (ws) => {
      if (ws.url().includes('/hubs/generation')) {
        ws.on('framereceived', (ev) => {
          if (typeof ev.payload === 'string') signalrFrames.push(ev.payload);
        });
      }
    });

    await page.goto('/auth');
    await page.getByLabel(/Adresse e-mail/i).fill('etudiant@mnemosphere.local');
    await page.getByLabel(/Mot de passe/i).fill('Etudiant!Mnemo2026');
    await page.locator('form').getByRole('button', { name: /^Connexion$/i }).click();
    await expect(page).toHaveURL(/\/library/);

    // Go to Generate page and launch a 3-room exhibition
    await page.getByRole('link', { name: /Générer/i }).first().click();
    await expect(page).toHaveURL(/\/generate/);
    const topic = "L'histoire d'Internet E2E";
    await page.getByLabel(/Sujet de l'exposition/i).fill(topic);
    await page.getByLabel(/Nombre de salles/i).selectOption('3');
    await page.getByRole('button', { name: /Lancer la génération/i }).click();

    // Progressive room cards appear and SignalR frames arrive (F04 / R02)
    await expect(page.getByText(/3 objets validés|objets validés/i).first()).toBeVisible({ timeout: 60000 });
    await expect(page.getByText(/Prêt/i).first()).toBeVisible({ timeout: 60000 });
    await expect
      .poll(() => signalrFrames.some((f) => f.includes('RoomGenerated') || f.includes('GenerationStatus')), {
        timeout: 5000,
      })
      .toBe(true);

    // Open museum viewer and switch to 2D reading mode to test guide drawer + feedback deterministically
    await page.getByRole('link', { name: /Ouvrir la visite/i }).click();
    await expect(page).toHaveURL(/\/museums\//);
    const createdMuseumUrl = page.url();
    const createdMuseumId = createdMuseumUrl.split('/museums/')[1]?.split(/[?#]/)[0];
    expect(createdMuseumId).toBeTruthy();
    await expect(page.getByTestId('ai-disclaimer').first()).toBeVisible();

    await page.getByRole('button', { name: /Mode 2D/i }).click();
    await expect(page.getByTestId('reading-mode-2d')).toBeVisible();

    // Open Guide IA drawer and ask a contextual question
    await page.getByRole('button', { name: /Détails & guide IA/i }).first().click();
    await expect(page.getByRole('dialog')).toBeVisible();
    await page.getByLabel(/Votre question au guide IA/i).fill('Peux-tu résumer cette fiche ?');
    await page.getByRole('dialog').locator('button[type="submit"]').click();
    await expect(page.locator('.chat-a').first()).toBeVisible({ timeout: 15000 });

    // Close drawer with Escape (keyboard accessibility)
    await page.keyboard.press('Escape');
    await expect(page.getByRole('dialog')).toBeHidden();

    // Submit museum feedback (F11)
    await page.getByRole('button', { name: /^Utile$/i }).click();
    await page.getByRole('button', { name: /Envoyer le retour/i }).click();
    await expect(page.getByText(/Merci pour votre retour/i)).toBeVisible();

    // Clean up specifically the created museum in Library (wait for list load first)
    await page.getByRole('link', { name: /Bibliothèque/i }).click();
    await expect(page).toHaveURL(/\/library/);
    const cards = page.locator('article.card');
    await expect(cards.first()).toBeVisible();
    const targetCard = cards.filter({ has: page.locator(`a[href="/museums/${createdMuseumId}"]`) });
    await expect(targetCard).toBeVisible();
    page.once('dialog', (d) => d.accept());
    await targetCard.getByRole('button', { name: /Supprimer/i }).click();
    await expect(targetCard).toHaveCount(0);
  });

  test('offline visit keeps already-loaded local museum content and drawer readable (R06)', async ({ page, context }) => {
    await page.goto('/shared/demo-internet-2026');
    await page.getByRole('button', { name: /Mode 2D/i }).click();
    await expect(page.getByTestId('reading-mode-2d')).toBeVisible();
    await expect(page.getByRole('heading', { name: 'ARPANET', exact: true })).toBeVisible();

    // Ensure local SVG images are fetched before going offline
    const imgs = page.locator('img');
    const imgCount = await imgs.count();
    expect(imgCount).toBeGreaterThan(0);
    for (let i = 0; i < imgCount; i++) {
      const img = imgs.nth(i);
      await img.scrollIntoViewIfNeeded();
      await expect(img).toHaveJSProperty('complete', true);
    }

    await context.setOffline(true);
    try {
      await expect(page.getByRole('heading', { name: 'ARPANET', exact: true })).toBeVisible();
      await expect(page.getByText(/TCP\/IP/i).first()).toBeVisible();

      // Verify opening an exhibit detail drawer still displays local content while offline
      await page.getByRole('button', { name: /Détails & guide IA/i }).first().click();
      await expect(page.getByRole('dialog')).toBeVisible();
      await expect(page.getByRole('dialog')).toContainText(/1969/);
      await page.keyboard.press('Escape');
      await expect(page.getByRole('dialog')).toBeHidden();
    } finally {
      await context.setOffline(false);
    }
  });

  test('admin can view Pilotage IA dashboard and metrics (F12)', async ({ page }) => {
    await page.goto('/auth');
    await page.getByLabel(/Adresse e-mail/i).fill('admin@mnemosphere.local');
    await page.getByLabel(/Mot de passe/i).fill('Admin!Mnemo2026');
    await page.locator('form').getByRole('button', { name: /^Connexion$/i }).click();
    await expect(page).toHaveURL(/\/library/);

    await page.getByRole('link', { name: /Pilotage IA/i }).click();
    await expect(page).toHaveURL(/\/admin/);
    await expect(page.getByRole('heading', { name: /Pilotage IA/i })).toBeVisible();
    await expect(page.getByText(/JSON valide au 1er essai/i)).toBeVisible();
    await expect(page.getByRole('heading', { name: /Journal d'audit/i })).toBeVisible();
  });
});
