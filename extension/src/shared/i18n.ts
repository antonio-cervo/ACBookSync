// Messaggi localizzati da public/_locales (en predefinito, it). Usa l'API nativa chrome/browser.i18n,
// disponibile sia nel service worker sia nella pagina opzioni. Nei test (Node, senza API del browser)
// restituisce la chiave stessa, così la logica resta verificabile senza dipendere dalla lingua.

type I18nApi = { getMessage(key: string, substitutions?: string | string[]): string };

function nativeI18n(): I18nApi | undefined {
  const g = globalThis as { browser?: { i18n?: I18nApi }; chrome?: { i18n?: I18nApi } };
  return g.browser?.i18n ?? g.chrome?.i18n;
}

export function t(key: string, ...substitutions: string[]): string {
  const message = nativeI18n()?.getMessage(key, substitutions);
  return message || key;
}

// Sostituisce il testo degli elementi con data-i18n e il placeholder di quelli con
// data-i18n-placeholder con le traduzioni corrispondenti.
export function localizeDocument(root: Document = document): void {
  root.querySelectorAll<HTMLElement>("[data-i18n]").forEach((el) => {
    el.textContent = t(el.dataset.i18n!);
  });
  root.querySelectorAll<HTMLInputElement>("[data-i18n-placeholder]").forEach((el) => {
    el.placeholder = t(el.dataset.i18nPlaceholder!);
  });
  root.title = t("optionsTitle");
  // @@ui_locale è un messaggio predefinito del browser (es. "it" o "en_US")
  const uiLocale = nativeI18n()?.getMessage("@@ui_locale");
  if (uiLocale) {
    root.documentElement.lang = uiLocale.replace("_", "-");
  }
}
