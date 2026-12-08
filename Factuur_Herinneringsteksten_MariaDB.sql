-- Uitgaande facturen: de mailtekst bij een 1e en een 2e herinnering aanpasbaar maken (verzoek Edwin, 7-12-2026).
-- Vier tekstkolommen in General_settings, naast de bestaande eInvoiceMailTekst_NL en _EN. Ze blijven leeg: zolang een
-- kolom leeg is, gebruikt de app de ingebouwde tekst. Aanpassen doe je in de app: Beheer > Instellingen > tab Facturen.
--
-- Zelf draaien op de database van de app. Meerdere keren draaien kan geen kwaad. Zonder dit script werken de
-- herinneringen gewoon met de ingebouwde teksten; alleen aanpassen in de app kan dan niet.

ALTER TABLE `General_settings`
    ADD COLUMN IF NOT EXISTS `eInvoiceHerinnering1_NL` TEXT NULL,
    ADD COLUMN IF NOT EXISTS `eInvoiceHerinnering1_EN` TEXT NULL,
    ADD COLUMN IF NOT EXISTS `eInvoiceHerinnering2_NL` TEXT NULL,
    ADD COLUMN IF NOT EXISTS `eInvoiceHerinnering2_EN` TEXT NULL;
