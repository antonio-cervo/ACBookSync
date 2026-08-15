# Installare ACBookSync su NAS Synology (Container Manager)

Guida pensata per chi non ha esperienza con Docker: nessuna riga di comando, nessuna
compilazione. Il server gira come container usando l'immagine gia' pronta pubblicata su
GitHub Container Registry (`ghcr.io/antonio-cervo/acbooksync-server`).

## Cosa serve

- Un NAS Synology con **DSM 7.2 o superiore** e il pacchetto **Container Manager** installato
  (Centro Pacchetti → cerca "Container Manager" → Installa). Su DSM piu' vecchi il pacchetto si
  chiama "Docker": la UI e' leggermente diversa ma i passaggi sono equivalenti (usa Portainer/
  build method "Repository" come indicato nel [README principale](../README.md)).
- Container Manager e' disponibile solo sui modelli Synology **x86_64** (Intel/AMD) — la maggior
  parte dei NAS "da salotto" recenti. Sui modelli ARM economici (es. serie `j`) non e' installabile.
- 5 minuti e un browser aperto sul pannello DSM del NAS.

## 1. Crea il progetto in Container Manager

1. Apri **Container Manager** → scheda **Progetto** → **Crea**.
2. **Nome progetto**: `acbooksync` (diventa anche il nome della cartella condivisa che DSM crea
   per il progetto, sotto `/docker/acbooksync/`).
3. **Percorso**: lascia quello proposto da DSM (di default `docker/acbooksync`).
4. In **Origine**, scegli **Crea docker-compose.yml** e incolla il contenuto qui sotto (identico
   al file [`deploy/synology/docker-compose.yml`](../deploy/synology/docker-compose.yml) di
   questo repository):

```yaml
services:
  acbooksync-server:
    image: ghcr.io/antonio-cervo/acbooksync-server:latest
    ports:
      - "5580:8080"
    volumes:
      - ./data:/app/data
    environment:
      - ACBOOKSYNC_ADMIN_SEED_TOKEN=cambia-questo-token-prima-del-primo-avvio
      - ConnectionStrings__Default=Data Source=/app/data/booksync.db
      - ASPNETCORE_URLS=http://+:8080
    restart: on-failure
    mem_limit: 256m
    logging:
      driver: json-file
      options:
        max-size: "10m"
        max-file: "3"
    healthcheck:
      test: ["CMD", "curl", "-f", "http://localhost:8080/health"]
      interval: 30s
      timeout: 5s
      retries: 3
```

## 2. Scegli un token admin sicuro

Prima di avviare il progetto, sostituisci `cambia-questo-token-prima-del-primo-avvio` nel campo
`ACBOOKSYNC_ADMIN_SEED_TOKEN` con una stringa lunga e casuale: e' la password con cui gestirai
i dispositivi collegati. Alcuni modi rapidi per generarne una:

- Da un PC con Mac/Linux/WSL: `openssl rand -base64 32`
- Da Windows PowerShell: `[Convert]::ToBase64String((1..32|%{Get-Random -Max 256}))`
- In alternativa, un qualsiasi generatore di password (almeno 32 caratteri, lettere+numeri+simboli).

> Questo valore viene usato **solo al primissimo avvio** per creare il device admin: se il device
> admin esiste gia' (riavvii successivi, aggiornamenti), viene ignorato. Salvalo comunque subito
> in un password manager: e' l'unico modo per accedere alla gestione dei dispositivi.

## 3. Avvia il progetto

1. Clicca **Avanti** due volte, poi **Fine**: Container Manager scarica l'immagine e avvia il
   container.
2. Dopo qualche secondo, nella scheda **Container**, `acbooksync-server` deve mostrare lo stato
   **In esecuzione** e, passando il mouse sull'healthcheck, **healthy**.

Se resta su `unhealthy` per piu' di un minuto, apri i **Log** del container dalla stessa schermata
prima di procedere (vedi [Risoluzione problemi](#risoluzione-problemi) sotto).

## 4. Apri la pagina di amministrazione

Nel browser, vai su `http://<ip-del-nas>:5580/admin.html` (trovi l'IP del NAS in **Pannello di
Controllo → Info Centro**). Incolla il token scelto al passo 2 nel campo **Admin token** e premi
**Connetti**: da qui puoi creare i device per l'estensione browser e per il client desktop, e
rigenerare/revocare token in qualsiasi momento.

Il file [Manuale-ACBookSync.docx](Manuale-ACBookSync.docx) descrive nel dettaglio come collegare
estensione Chrome/Firefox e client desktop una volta creato un device.

## Sicurezza

- **Non esporre la porta 5580 direttamente su Internet.** Se vuoi sincronizzare anche da fuori
  casa, mettici davanti un reverse proxy HTTPS (Synology ha "Server proxy inverso" integrato in
  **Pannello di Controllo → Portale di accesso**) con un certificato valido, oppure usa una VPN
  verso la tua rete locale.
- Il token admin usato al primo avvio resta scritto in chiaro nella configurazione del progetto
  (Container Manager → progetto → Modifica). Dopo il primo avvio puoi rigenerarlo dalla pagina
  `admin.html` ("Rigenera token" sulla riga del device admin): il nuovo token non tocca piu' la
  variabile d'ambiente, quindi anche se qualcuno leggesse il docker-compose in seguito non
  troverebbe piu' quello attivo.
- I token dei device (estensione, client) sono diversi da quello admin e sono revocabili
  singolarmente in ogni momento dalla pagina admin, senza dover riavviare il container.

## Aggiornare alla versione piu' recente

Container Manager → progetto `acbooksync` → **Azione → Ricostruisci**: scarica l'ultima immagine
`:latest` da GHCR e ricrea il container. Il database SQLite (cartella `data/` del progetto)
non viene toccato.

## Backup

Tutto lo stato persistente e' nel file `booksync.db` dentro la cartella `data/` del progetto
(visibile in **File Station**, sotto `docker/acbooksync/data/`). Basta copiarla altrove
periodicamente (o includerla nel piano di backup Hyper Backup del NAS) per avere un backup
completo: device registrati e preferiti sincronizzati.

## Risoluzione problemi

| Sintomo | Causa probabile | Soluzione |
| --- | --- | --- |
| Il container resta `unhealthy` | Il server non risponde ancora su `/health`, o e' crashato | Apri i Log del container in Container Manager: se compare un errore all'avvio, verifica che la variabile `ACBOOKSYNC_ADMIN_SEED_TOKEN` sia impostata (anche vuota va bene dopo il primo device admin creato, ma deve esistere la riga). |
| Errore "porta 5580 gia' in uso" | Un altro servizio del NAS usa gia' quella porta | Cambia il primo numero in `ports: - "5580:8080"` (es. `5680:8080`) e aggiorna l'URL usato in `admin.html` di conseguenza. |
| `admin.html` dice "Token non valido o revocato" | Token admin sbagliato, oppure il device admin esisteva gia' da un avvio precedente con un token diverso | Usa il token effettivamente attivo. Se l'hai perso, vedi la sezione "Recovery vs rotazione dell'admin token" nel [README principale](../README.md). |
| L'immagine non si scarica ("access denied" / "not found") | Il pacchetto GHCR e' ancora privato o il nome immagine e' cambiato | Verifica su https://github.com/antonio-cervo/ACBookSync/pkgs/container/acbooksync-server che l'immagine sia pubblica; altrimenti apri una issue sul repository. |
