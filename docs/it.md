# Abbonamenti — Guida all’uso (Italiano)

Applicazione desktop per Windows 11 per gestire abbonamenti, date di pagamento o rinnovo, scadenza delle carte e avvisi. Versione **1.0.6**.

## Panoramica

Non viene mai salvato il numero completo della carta: solo circuito, banca, ultime 4 cifre e scadenza. I dati restano sul PC (`%LocalAppData%\Suscripciones\`).

La data che vedi nell’elenco **non è sempre una scadenza**:

- Con **rinnovo automatico** è la data del **prossimo pagamento / rinnovo** (ad esempio il mese successivo in un piano mensile).
- Con **rinnovo interrotto** è la data in cui l’abbonamento **termina**.
- **Lifetime** non ha calendario di pagamenti né scadenza.

## Schermate

### Abbonamenti

Elenco principale con riepilogo (spesa del **mese successivo** separata per periodicità, attivi, prossimo pagamento), ricerca, filtri di stato e **filtro per carta**.

Ogni riga mostra immagine o iniziale, piano, periodicità, rinnovo, carta, account, promozioni/vantaggi, prezzo del periodo corrente e giorni rimanenti.

Azioni rapide:

- Aprire i siti web configurati
- Mettere in pausa / riprendere il rinnovo automatico
- Modificare o eliminare

### Statistiche

In alto: spese mensili (mese precedente con nome, mese successivo e media). In basso: spese annuali passate. A destra: pagamenti annuali da effettuare raggruppati per mese di addebito.

### Carte

Metodi di pagamento (Visa, Mastercard, Diners, American Express o altri circuiti che aggiungi), con immagine opzionale (ritagliabile come negli abbonamenti). Puoi collegarle agli abbonamenti e ricevere avvisi prima della scadenza. Puoi anche indicare una **data di inizio**: l’avviso è 11 mesi dopo (modificabile) e può avere un messaggio facoltativo.

### Certificati

Data di scadenza, avviso (come gli abbonamenti) e immagine facoltativa.

### Avvisi

- **Prossime scadenze**: pagamenti/rinnovi, scadenze carte, promemoria di inizio carta e scadenze certificati.
- **Cronologia**: avvisi già mostrati.
- **Controlla ora**: esegue subito il controllo.

### Attenzione

Schermata separata per ciò che va controllato subito:

- abbonamenti, carte o certificati **con avvisi attivi**, oppure
- a **3 giorni o meno** dal prossimo pagamento, scadenza o promemoria di inizio carta, **anche senza avvisi configurati**.

### Impostazioni

Antelazione e ora predefinite degli avvisi, avvisi carte, circuiti disponibili, **aspetto** (tema di sistema chiaro/scuro, Midnight Blue, Smeraldo, Blu/Arancio elettrico, Ametista o temi personalizzati), valuta, avvio con Windows, esecuzione in background alla chiusura e cartella dei dati.

**Esporta / importa:** in Dati puoi salvare un backup **ZIP** (dati + immagini) o **JSON** (solo dati, stesso formato di `data.json`). L’importazione **sostituisce** abbonamenti, carte, avvisi e impostazioni attuali.

## Lingua

Bandiera in alto a destra:

1. **Automatica** — lingua di Windows (inglese se non supportata).
2. Español, English, Italiano, Deutsch, Français.

Il cambio è immediato e viene salvato. Aggiorna anche icona di sistema, notifiche, finestre di dialogo e formato di date e numeri.

## Aggiungere o modificare un abbonamento

### Servizio

- **Abbonato a**: nome del servizio (obbligatorio).
- **Sottoscritto tramite**: App Store, sito, ecc.
- **Utente o email**: account usato sul servizio.
- **Immagine**: facoltativa; scegliendola (o con **Regola regione**) trascina per scegliere la zona nel riquadro e usa lo zoom **50 %–250 %** (allontanare riduce il soggetto; avvicinare mostra più dettaglio).
- **Siti web**: una o più URL (con etichetta). Dall’elenco principale le apri con l’icona del collegamento.

### Piano

Tipo di piano (Pro, Premium…), caratteristiche originali e vantaggi (token, crediti, denaro o altro).

### Tipo di abbonamento

| Tipo | Comportamento |
| --- | --- |
| **A pagamento** | Addebito periodico normale. |
| **Gratuito** | Nessun addebito, oppure periodi gratis prima del pagamento. |
| **Lifetime** | Pagamento unico; senza rinnovo né scadenza. |
| **Non definito** | Tipo di pagamento non ancora impostato. |

### Addebito e date

- Prezzo, valuta e periodicità (settimanale, quindicinale, mensile, bimestrale, trimestrale, semestrale, annuale o personalizzata).
- **Data di sottoscrizione**.
- **Data di scadenza / prossimo pagamento**: per impostazione predefinita è **disabilitata e calcolata automaticamente** (inizio + periodicità). Spunta “indica manualmente” solo se vuoi fissarla tu.
- **Rinnovo**: automatico o interrotto (non vale per Lifetime).
- **Carta di pagamento**: facoltativa.

Gli addebiti del giorno 31 si calcolano da una data ancora: dopo un mese corto possono cadere il 28, poi tornano al 31 quando il mese lo consente.

### Promozioni

Puoi aggiungerne diverse. Tipi:

1. **% Sconto** — percentuale, durata e se il prezzo è quello **attuale (scontato)** o **finale**
2. **Tempo gratis** — dall’inizio o dopo il primo pagamento; durata o data di inizio pagamento
3. **Upgrade del piano** — piano in promo (es. Pro) e piano dopo (es. Basic), con durata

Al termine torna la **tariffa/piano normali**. Elenco, tooltip, **Avvisi** e **Attenzione** mostrano prezzo/piano attuali e successivi.

### Avvisi dell’abbonamento

- Usare il valore globale (7 giorni prima di default)
- Giorni personalizzati (`7, 3, 1`; `0` = lo stesso giorno)
- Una data specifica prima del pagamento
- Ora personalizzata
- Disattivare gli avvisi di data
- **Avvisami se cambiano importo o metodo di pagamento** (salva un riferimento di data, importo e carta)

## Carte

Creazione/modifica: immagine opzionale, circuito, ultime 4 cifre, banca, credito/debito, mese/anno di scadenza, data di inizio con avviso a 11 mesi (messaggio facoltativo) e giorni di preavviso di scadenza.

## Certificati

Nome, emittente, data di scadenza, avviso e immagine facoltativa.

## In background

- Chiudendo la finestra (se attivo) l’app resta nell’**icona della barra delle applicazioni**.
- Clic sull’icona: apri. Menu: apri, aggiungi, controlla avvisi, esci.
- Può **avviarsi con Windows** in background.
- Una sola istanza: riaprirla porta in primo piano quella esistente.

Gli avvisi compaiono come balloon. I controlli avvengono circa ogni 30 secondi e alla ripresa del PC.

## Dove sono i dati

`%LocalAppData%\Suscripciones\`

- `data.json` (+ `.bak`)
- `images\`
- `error.log` solo in caso di errore imprevisto

Usa `SUSCRIPCIONES_DATA` per un’altra cartella.

## Consigli rapidi

1. Piano mensile con rinnovo automatico → la data è il **prossimo addebito**, non “quando finisce”.
2. Lifetime → niente avvisi di rinnovo.
3. Promo o mesi gratis → configuralli in **Promozioni**; al termine torna la tariffa/piano normali.
4. Usa **Attenzione** come checklist dell’urgente.
5. Cambia lingua con la bandiera; non serve riavviare.
