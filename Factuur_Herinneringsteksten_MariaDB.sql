-- Uitgaande facturen: de mailtekst bij een 1e en een 2e herinnering aanpasbaar maken (verzoek Edwin, 7-12-2026).
-- Vier tekstkolommen in General_settings, naast de bestaande eInvoiceMailTekst_NL en _EN, gevuld met de teksten van
-- Edwin (en een Engelse vertaling). Daarna aanpassen in de app: Beheer > Instellingen > tab Facturen.
--
-- Zelf draaien op de database van de app. Meerdere keren draaien kan geen kwaad: een tekst die al is ingevuld of in de
-- app is aangepast blijft staan; alleen een leeg vak krijgt de tekst hieronder. Zonder dit script werken de herinneringen
-- met dezelfde teksten, ingebouwd in de app; alleen aanpassen in de app kan dan niet.
--
-- Invulvelden: {fn} factuurnummer, {factuurdatum}, {bedrag} (inclusief btw), {contact} (contactpersoon voor facturen,
-- anders heer/mevrouw), {herinnering1} (datum van de eerste herinnering), {uiterlijk} (vandaag plus 7 dagen),
-- {iban} en {bedrijf} (de BV die factureert), {naam} (wie de mail verstuurt).

ALTER TABLE `General_settings`
    ADD COLUMN IF NOT EXISTS `eInvoiceHerinnering1_NL` TEXT NULL,
    ADD COLUMN IF NOT EXISTS `eInvoiceHerinnering1_EN` TEXT NULL,
    ADD COLUMN IF NOT EXISTS `eInvoiceHerinnering2_NL` TEXT NULL,
    ADD COLUMN IF NOT EXISTS `eInvoiceHerinnering2_EN` TEXT NULL;

-- 1e herinnering, Nederlands
UPDATE `General_settings` SET `eInvoiceHerinnering1_NL` =
'Beste heer/mevrouw,

Graag uw aandacht voor onze betalingsherinnering in de bijlage.'
WHERE COALESCE(TRIM(`eInvoiceHerinnering1_NL`), '') = '';

-- 1e herinnering, Engels
UPDATE `General_settings` SET `eInvoiceHerinnering1_EN` =
'Dear sir/madam,

We would like to draw your attention to our payment reminder in the attachment.'
WHERE COALESCE(TRIM(`eInvoiceHerinnering1_EN`), '') = '';

-- 2e herinnering, Nederlands
UPDATE `General_settings` SET `eInvoiceHerinnering2_NL` =
'Beste {contact},

Op {herinnering1} hebben wij u reeds een betalingsherinnering gestuurd voor factuur {fn} van {factuurdatum} ter grootte van {bedrag}.

Tot op heden hebben wij de betaling nog niet ontvangen. Het openstaande bedrag bedraagt nog steeds {bedrag}.

Wij verzoeken u vriendelijk doch dringend het openstaande bedrag binnen 7 dagen na heden (uiterlijk {uiterlijk}) over te maken op rekeningnummer:

{iban}
t.n.v. {bedrijf}
o.v.v. factuur {fn}

Mocht de betaling in de tussentijd al zijn verricht, dan kunt u deze e-mail als niet verzonden beschouwen.

Indien u vragen heeft over de factuur of de betaling, neem dan gerust contact met ons op.

Bij uitblijven van betaling binnen de gestelde termijn zijn wij genoodzaakt het openstaande bedrag uit handen te geven aan een incassobureau. De hieruit voortvloeiende kosten komen voor uw rekening.

Wij rekenen op een spoedige betaling.

Met vriendelijke groet,

{naam}
{bedrijf}'
WHERE COALESCE(TRIM(`eInvoiceHerinnering2_NL`), '') = '';

-- 2e herinnering, Engels
UPDATE `General_settings` SET `eInvoiceHerinnering2_EN` =
'Dear {contact},

On {herinnering1} we sent you a payment reminder for invoice {fn} dated {factuurdatum} for the amount of {bedrag}.

To date we have not received your payment. The outstanding amount is still {bedrag}.

We kindly but urgently request you to transfer the outstanding amount within 7 days from today (no later than {uiterlijk}) to account number:

{iban}
in the name of {bedrijf}
quoting invoice {fn}

If you have made the payment in the meantime, please disregard this e-mail.

If you have any questions about the invoice or the payment, please feel free to contact us.

If payment is not received within the stated period, we will be forced to hand over the outstanding amount to a debt collection agency. The resulting costs will be for your account.

We count on your prompt payment.

Kind regards,

{naam}
{bedrijf}'
WHERE COALESCE(TRIM(`eInvoiceHerinnering2_EN`), '') = '';
