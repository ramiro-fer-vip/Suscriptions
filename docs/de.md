# Abonnements — Bedienungsanleitung (Deutsch)

Desktop-App für Windows 11 zur Verwaltung von Abonnements, Zahlungs- bzw. Verlängerungsdaten, Kartenablauf und Benachrichtigungen. Version **1.0.6**.

## Überblick

Die vollständige Kartennummer wird nie gespeichert – nur Marke, Bank, die letzten 4 Ziffern und das Ablaufdatum. Die Daten bleiben auf dem PC (`%LocalAppData%\Suscripciones\`).

Das Datum in der Liste ist **nicht immer ein Enddatum**:

- Bei **automatischer Verlängerung** ist es das **nächste Zahlungs-/Verlängerungsdatum** (z. B. nächster Monat bei monatlichem Tarif).
- Bei **beendeter Verlängerung** ist es das Datum, an dem das Abonnement **endet**.
- **Lifetime** hat keinen Zahlungsplan und kein Ablaufdatum.

## Bildschirme

### Abonnements

Hauptliste mit Übersicht (Kosten des **nächsten Monats** nach Abrechnungszeitraum getrennt, aktive Einträge, nächste Zahlung), Suche, Statusfiltern und **Filter nach Karte**.

Jede Zeile zeigt Bild oder Initial, Tarif, Abrechnungszeitraum, Verlängerung, Karte, Konto, Aktionen/Leistungen, Preis der aktuellen Periode und verbleibende Tage.

Schnellaktionen:

- Hinterlegte Website(s) öffnen
- Automatische Verlängerung pausieren / fortsetzen
- Bearbeiten oder löschen

### Statistiken

Oben: monatliche Ausgaben (Vormonat mit Name, Folgemonat und Durchschnitt). Unten: vergangene Jahresausgaben. Rechts: anstehende Jahreszahlungen nach Abbuchungsmonat.

### Karten

Zahlungsmittel (Visa, Mastercard, Diners, American Express oder selbst hinzugefügte Marken), optional mit Bild (zuschneidbar wie bei Abonnements). Mit Abonnements verknüpfen und vor dem Ablauf benachrichtigen lassen. Optional ein **Startdatum**: der Hinweis liegt 11 Monate später (änderbar) und kann einen eigenen Text haben.

### Zertifikate

Ablaufdatum, Hinweis (wie bei Abonnements) und optionales Bild.

### Benachrichtigungen

- **Nächste Fälligkeiten**: Zahlungen/Verlängerungen, Kartenabläufe, Karten-Starthinweise und Zertifikatsabläufe.
- **Verlauf**: bereits angezeigte Hinweise.
- **Jetzt prüfen**: Prüfung sofort ausführen.

### Achtung

Eigener Bildschirm für das, was jetzt wichtig ist:

- Abonnements, Karten oder Zertifikate **mit aktiven Warnungen**, oder
- innerhalb von **3 Tagen** bis zur nächsten Zahlung, zum Ablauf oder zum Karten-Starthinweis, **auch ohne konfigurierte Warnungen**.

### Einstellungen

Standard-Vorlauf und Uhrzeit der Hinweise, Kartenwarnungen, verfügbare Marken, **Darstellung** (System hell/dunkel, Midnight Blue, Smaragd, elektrisches Blau/Orange, Amethyst oder eigene Designs), Währung, Start mit Windows, Hintergrundbetrieb beim Schließen und Datenordner.

**Exportieren / importieren:** unter Daten können Sie eine **ZIP**-Sicherung (Daten + Bilder) oder **JSON** (nur Daten, gleiches Format wie `data.json`) speichern. Der Import **ersetzt** aktuelle Abonnements, Karten, Hinweise und Einstellungen.

## Sprache

Flagge oben rechts:

1. **Automatisch** — Windows-Oberflächensprache (Englisch, falls nicht unterstützt).
2. Español, English, Italiano, Deutsch, Français.

Der Wechsel ist sofort wirksam und wird gespeichert. Er betrifft auch Infobereich, Benachrichtigungen, Dialoge sowie Datums- und Zahlenformat.

## Abonnement hinzufügen oder bearbeiten

### Dienst

- **Abonniert bei**: Dienstname (pflichtig).
- **Abgeschlossen über**: App Store, Website usw.
- **Benutzername oder E-Mail**: Konto beim Dienst.
- **Bild**: optional; beim Auswählen (oder **Bereich anpassen**) ziehen Sie, um den Ausschnitt zu wählen, und zoomen **50 %–250 %** (Herauszoomen verkleinert das Motiv; Hereinzoomen zeigt mehr Detail).
- **Websites**: eine oder mehrere URLs (mit Bezeichnung). Aus der Hauptliste per Link-Symbol öffnen.

### Tarif

Tarifart (Pro, Premium…), ursprüngliche Merkmale und Leistungen (Tokens, Guthaben, Geld oder anderes).

### Abonnementstyp

| Typ | Verhalten |
| --- | --- |
| **Kostenpflichtig** | Übliche wiederkehrende Abbuchung. |
| **Kostenlos** | Keine Abbuchung oder Gratiszeiträume vor dem ersten Preis. |
| **Lifetime** | Einmalzahlung; keine Verlängerung und kein Ablauf. |
| **Offen** | Zahlungsart noch nicht festgelegt. |

### Abrechnung und Daten

- Preis, Währung und Zeitraum (wöchentlich, zweiwöchentlich, monatlich, zweimonatlich, vierteljährlich, halbjährlich, jährlich oder benutzerdefiniert).
- **Abschlussdatum**.
- **Fälligkeit / nächste Zahlung**: standardmäßig **deaktiviert und automatisch berechnet** (Start + Zeitraum). Nur bei Bedarf „manuell angeben“ aktivieren.
- **Verlängerung**: automatisch oder beendet (nicht bei Lifetime).
- **Zahlungskarte**: optional.

Abbuchungen am 31. werden von einem Ankerdatum aus berechnet: nach einem kurzen Monat können sie auf den 28. fallen und kehren zum 31. zurück, sobald der Monat es erlaubt.

### Aktionen

Sie können mehrere hinzufügen. Arten:

1. **% Rabatt** — Prozentsatz, Dauer und ob der Preis der **aktuelle (rabattierte)** oder der **Endpreis** ist
2. **Gratiszeit** — ab Beginn oder nach der ersten Zahlung; Dauer oder konkretes Zahlungsbeginn-Datum
3. **Tarif-Upgrade** — Tarif während der Aktion (z. B. Pro) und danach (z. B. Basic), mit Dauer

Danach gilt wieder der **normale Preis/Tarif**. Liste, Tooltips, **Hinweise** und **Aufmerksamkeit** zeigen aktuellen und späteren Preis/Tarif.

### Hinweise zum Abonnement

- Globalen Standard verwenden (standardmäßig 7 Tage vorher)
- Eigene Tage (`7, 3, 1`; `0` = am selben Tag)
- Ein bestimmtes Datum vor der Zahlung
- Eigene Uhrzeit
- Datumshinweise deaktivieren
- **Benachrichtigen bei Änderung von Betrag oder Zahlungsmethode** (speichert Referenz für Datum, Betrag und Karte)

## Karten

Anlegen/Bearbeiten: optionales Bild, Marke, letzte 4 Ziffern, Bank, Kredit/Debit, Ablaufmonat/-jahr, Startdatum mit Hinweis nach 11 Monaten (optionaler Text) und Vorlauf der Ablaufwarnung.

## Zertifikate

Name, Aussteller, Ablaufdatum, Hinweis und optionales Bild.

## Hintergrund

- Beim Schließen des Fensters (falls aktiv) bleibt die App im **Infobereich**.
- Klick auf das Symbol: öffnen. Menü: öffnen, hinzufügen, prüfen, beenden.
- Kann **mit Windows** im Hintergrund starten.
- Nur eine Instanz: erneutes Starten holt das bestehende Fenster nach vorn.

Hinweise erscheinen als Balloon. Prüfungen etwa alle 30 Sekunden und nach dem Fortsetzen des PCs.

## Speicherort der Daten

`%LocalAppData%\Suscripciones\`

- `data.json` (+ `.bak`)
- `images\`
- `error.log` nur bei unerwarteten Fehlern

Mit `SUSCRIPCIONES_DATA` einen anderen Ordner nutzen.

## Kurztipps

1. Monatlicher Tarif mit automatischer Verlängerung → Datum = **nächste Abbuchung**, nicht „wann es endet“.
2. Lifetime → keine Verlängerungshinweise.
3. Aktion oder Gratis-Monate → unter **Aktionen** eintragen; danach gilt wieder der normale Preis/Tarif.
4. **Achtung** als Checkliste für Dringendes nutzen.
5. Sprache über die Flagge wechseln; kein Neustart nötig.
