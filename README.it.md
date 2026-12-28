<div align="center">

<img src="src/Piccino/wwwroot/favicon.svg" width="96" alt="Logo di Piccino">

# Piccino

**Nomi brevi per i link che apri ogni giorno.**<br>
Scrivi `localhost:5211/gh` e si apre il tuo GitHub. Per Windows e Linux, solo sul tuo computer.

<p>
  <a href="https://github.com/ProjectFede/Piccino/releases/latest"><img src="assets/buttons/scarica.svg" alt="Scarica"></a>
  <a href="LICENSE"><img src="assets/buttons/licenza-mit.svg" alt="Licenza MIT"></a>
  <a href="src/Piccino/wwwroot/fonts/OFL.txt"><img src="assets/buttons/licenza-font.svg" alt="Licenza font"></a>
  <a href="https://dotnet.microsoft.com/download/dotnet/10.0"><img src="assets/buttons/dotnet.svg" alt=".NET 10"></a>
</p>

[A cosa serve](#a-cosa-serve) · [Avvio](#avvio) · [Cosa fa](#cosa-fa) · [Scelte tecniche](#scelte-tecniche) · [Privacy](#dati-e-privacy)

[English](README.md) · **Italiano**

![Ricerca di un link, salvataggio di uno nuovo, apertura di un gruppo, nome scritto male e tema chiaro](assets/piccino.gif)

</div>

> L'interfaccia è in inglese.

## A cosa serve

Alcune pagine che apri ogni giorno hanno indirizzi impossibili da ricordare: una repository, una bacheca di ticket, un documento condiviso, un pannello di gestione. Finisci per cercarle nella cronologia, nelle vecchie chat o tra centinaia di preferiti.

Con Piccino dai a ognuna un nome breve e lo scrivi nella barra degli indirizzi. Per esempio:

| Scrivi | Si apre |
| --- | --- |
| `localhost:5211/ticket` | la bacheca dei ticket del tuo team, con i filtri già applicati |
| `localhost:5211/ore` | il foglio ore da compilare ogni venerdì |
| `localhost:5211/treno` | l'orario del treno che prendi per andare al lavoro |
| `p router` | la pagina di configurazione del router |

Per scrivere `p` al posto di `localhost:5211/` serve una breve impostazione, una volta sola: in Settings, accanto a "From the address bar", premi "Set up".

> [!NOTE]
> Piccino è per chi lo installa: i nomi brevi funzionano solo sul tuo computer, mentre l'app è avviata. Non serve a creare link da mandare ad altri.

Puoi anche:

- **Aggiornare un indirizzo che cambia.** Lo correggi una volta e continui a scrivere lo stesso nome.
- **Dare una scadenza** ai link che ti servono per poco, come quelli di un corso: dopo la data scelta non si aprono più.
- **Passare una pagina al tuo telefono.** Il QR code contiene l'indirizzo originale e non quello breve, quindi il telefono la apre anche senza Piccino.
- **Fare ordine.** Piccino ti mostra i link che non funzionano più e quelli che non apri mai.

## Avvio

### App per Windows

1. Scarica lo zip dall'[ultima release](https://github.com/ProjectFede/Piccino/releases/latest) ed estrailo.
2. Apri `Piccino.exe`: Piccino si apre in una finestra sua, usando Edge o Chrome. Non serve installare .NET.

I nomi brevi funzionano anche dopo aver chiuso la finestra. Per spegnere Piccino premi "Stop" in Settings. L'app non è firmata, quindi la prima volta Windows può mostrare un avviso.

### App per Linux

Per PC a 64 bit (x64), provata su Ubuntu 22.04. Non serve installare .NET.

1. Scarica il file `.tar.gz` dall'[ultima release](https://github.com/ProjectFede/Piccino/releases/latest) ed estrailo nella tua cartella personale.
2. Avvia Piccino: la pagina si apre nel browser.

   ```bash
   cd ~/Piccino
   ./Piccino
   ```

I nomi brevi funzionano finché il terminale resta aperto. Per spegnere Piccino premi "Stop" in Settings.

<details>
<summary><b>Avvio automatico, aggiornamento e rimozione su Linux</b></summary>

**Avvio automatico**

1. Crea il file `~/.config/systemd/user/piccino.service`:

   ```ini
   [Unit]
   Description=Piccino

   [Service]
   ExecStart=%h/Piccino/Piccino --OpenBrowser=false

   [Install]
   WantedBy=default.target
   ```

2. Attivalo, poi apri [localhost:5211](http://localhost:5211):

   ```bash
   systemctl --user enable --now piccino
   ```

**Aggiornare:** spegni Piccino e sostituisci la cartella. I link restano.

**Rimuovere:** se hai attivato l'avvio automatico, esegui `systemctl --user disable --now piccino` ed elimina il file del servizio. Poi elimina `~/Piccino` e `~/.net/Piccino`. Per cancellare anche i link elimina `~/.local/share/Piccino`.

</details>

### Dal codice

Serve [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

1. Scarica il progetto:

   ```powershell
   git clone https://github.com/ProjectFede/Piccino.git
   cd Piccino
   ```

2. Avvialo:

   ```powershell
   dotnet run --project src/Piccino
   ```

3. Apri [localhost:5211](http://localhost:5211).

Per spegnerlo premi `Ctrl+C` nel terminale. Il database si crea da solo al primo avvio.

## Cosa fa

**Aprire**

- **Una sola barra per tutto**: scrivi qualche lettera e premi Invio per aprire un link, oppure incolla un indirizzo per salvarlo.
- **Dalla barra degli indirizzi del browser**: dopo una breve impostazione, `p gh` apre il tuo GitHub.
- **Parte aggiuntiva**: se la attivi per `/gh`, `localhost:5211/gh/Piccino` apre quella repository.
- **Gruppi** che aprono più link insieme, nell'ordine che scegli: `/mattina` apre posta, calendario e ticket.
- **Link fissati**: fino a 5, sempre in alto.
- **Scorciatoia da tastiera** scelta da te per portare Piccino in primo piano (solo Windows).

![Il gruppo morning, con i link che apre in ordine](assets/groups.png)

**Salvare**

- **Nomi brevi** scelti da te o ricavati dal sito: `github.com` diventa `/github`.
- **Indirizzi più puliti**: dai link nuovi vengono tolti i parametri di tracciamento `utm_`.
- **Un pulsante nella barra dei preferiti** che salva la pagina che stai guardando, e **importazione** dei preferiti che hai già.
- **Tag colorati**, scadenza e limite di clic facoltativi.
- **QR code** con l'indirizzo originale, da leggere con il telefono o scaricare come immagine.

**Tenere in ordine**

- **Nomi scritti male**: `/trian` ti propone `/trains`, oppure ti permette di crearlo.
- **Da controllare**: link scaduti, link che non funzionano più e link che non hai mai aperto.
- **Statistiche**: ultimi 7 giorni per ogni link e ultimi 30 per tutti i link insieme.
- **Annulla** per 10 secondi dopo aver eliminato un link, e **selezione multipla** per modificarne più di uno insieme.
- **Backup** in un solo file, anche automatico una volta a settimana. Il ripristino non sovrascrive mai i tuoi link.
- **Tema chiaro e scuro**, con una pagina che si adatta alla finestra.

![La pagina di un nome che non esiste: propone /trains e permette di creare /trian](assets/missing.png)

## Scelte tecniche

ASP.NET Core con controller, Entity Framework Core con SQLite, xUnit. Il frontend è in HTML, CSS e JavaScript, senza framework e senza passaggi di build.

- **Clic contati nel database.** Contatore e limite si controllano con un solo aggiornamento atomico: due clic nello stesso istante non si perdono e il limite non si supera.
- **Nomi unici garantiti dal database.** Un indice unico, che non distingue maiuscole e minuscole, blocca i doppioni anche quando due richieste arrivano insieme.
- **Redirect 302 senza cache.** Ogni apertura passa da Piccino, quindi viene contata. Un link inesistente risponde 404, uno scaduto 410.
- **Operazioni multiple tutto o niente.** Se uno dei link selezionati non esiste più, o un backup non è valido, non cambia nulla.
- **Solo indirizzi `http` e `https`.** I dati inseriti non diventano mai HTML nella pagina.
- **Test su SQLite vero**, non su un database simulato, comprese le richieste contemporanee.

## Dati e privacy

Piccino risponde solo su `localhost` e non usa servizi esterni, account o tracciamento. Contatta internet solo quando premi "Check links now": chiede ai siti che hai salvato se la pagina esiste ancora, senza cookie e senza scaricarla.

I link sono in `%LOCALAPPDATA%\Piccino` su Windows e in `~/.local/share/Piccino` su Linux. Per farne una copia premi "Save" in Settings, oppure accendi il backup automatico.

## Sviluppo

```powershell
dotnet build
dotnet test
```

Con l'app avviata, l'API si può provare su [localhost:5211/scalar](http://localhost:5211/scalar).

```text
src/Piccino           applicazione e API
src/Piccino/wwwroot   pagina web
tests/Piccino.Tests   test
```

## Licenza

[MIT](LICENSE). Il font [Space Grotesk](https://github.com/floriankarsten/space-grotesk) è distribuito con licenza [SIL Open Font License](src/Piccino/wwwroot/fonts/OFL.txt).
