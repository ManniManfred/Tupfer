// Übersetzungen der Texte in den HTML- und JavaScript-Dateien (Ladeseite, Download-Seite, Fehlermeldungen).
// Die Texte des Designers selbst stehen in Tupfer.Designer/Lang/. Wie dort ist der deutsche Text der Schlüssel;
// {0}, {1} … sind Platzhalter. Die Tabelle ist reines JSON (LocTests prüft sie).
// Eingebunden als einfaches Skript, damit sie schon vor dem Laden der App bereitsteht.
(() => {
    const texts = {
        "Tupfer Designer wird geladen …": {
            "en": "Loading Tupfer Designer …",
            "fr": "Chargement de Tupfer Designer …",
            "nl": "Tupfer Designer wordt geladen …",
            "es": "Cargando Tupfer Designer …",
            "pt": "A carregar o Tupfer Designer …"
        },
        "Das dauert ungewöhnlich lange. Hilft Neuladen nicht, bitte die Website-Daten dieser Seite im Browser löschen.": {
            "en": "This is taking unusually long. If reloading does not help, please clear the site data for this page in the browser.",
            "fr": "C'est anormalement long. Si recharger la page n'aide pas, supprimer les données de ce site dans le navigateur.",
            "nl": "Dit duurt ongewoon lang. Helpt opnieuw laden niet, wis dan de websitegegevens van deze pagina in de browser.",
            "es": "Está tardando más de lo normal. Si volver a cargar no ayuda, borra los datos de este sitio en el navegador.",
            "pt": "Está a demorar mais do que o habitual. Se recarregar não ajudar, apague os dados deste site no navegador."
        },
        "Fehler beim Laden:": {
            "en": "Error while loading:",
            "fr": "Erreur lors du chargement :",
            "nl": "Fout bij het laden:",
            "es": "Error al cargar:",
            "pt": "Erro ao carregar:"
        },
        "Meldungen:": {
            "en": "Messages:",
            "fr": "Messages :",
            "nl": "Meldingen:",
            "es": "Mensajes:",
            "pt": "Mensagens:"
        },
        "Datei konnte nicht geladen werden: {0}": {
            "en": "File could not be loaded: {0}",
            "fr": "Le fichier n'a pas pu être chargé : {0}",
            "nl": "Bestand kon niet worden geladen: {0}",
            "es": "No se ha podido cargar el archivo: {0}",
            "pt": "Não foi possível carregar o ficheiro: {0}"
        },
        "Keine Datei gewählt.": {
            "en": "No file selected.",
            "fr": "Aucun fichier choisi.",
            "nl": "Geen bestand gekozen.",
            "es": "No se ha elegido ningún archivo.",
            "pt": "Nenhum ficheiro escolhido."
        },
        "{0} ist nicht erreichbar": {
            "en": "{0} cannot be reached",
            "fr": "{0} est inaccessible",
            "nl": "{0} is niet bereikbaar",
            "es": "{0} no está accesible",
            "pt": "{0} não está acessível"
        },
        "Lautschrift fehlgeschlagen: {0}": {
            "en": "Phonetic transcription failed: {0}",
            "fr": "Échec de la transcription phonétique : {0}",
            "nl": "Fonetisch schrift mislukt: {0}",
            "es": "Error en la transcripción fonética: {0}",
            "pt": "Falha na transcrição fonética: {0}"
        },
        "keine Ausgabe": {
            "en": "no output",
            "fr": "aucune sortie",
            "nl": "geen uitvoer",
            "es": "sin salida",
            "pt": "sem saída"
        },
        "Unbekannte Stimme „{0}“.": {
            "en": "Unknown voice “{0}”.",
            "fr": "Voix inconnue « {0} ».",
            "nl": "Onbekende stem „{0}”.",
            "es": "Voz desconocida «{0}».",
            "pt": "Voz desconhecida «{0}»."
        },
        "Der Browser erlaubt hier keine Aufnahme (nur über https oder localhost).": {
            "en": "The browser does not allow recording here (only via https or localhost).",
            "fr": "Le navigateur n'autorise pas l'enregistrement ici (seulement via https ou localhost).",
            "nl": "De browser staat hier geen opname toe (alleen via https of localhost).",
            "es": "El navegador no permite grabar aquí (solo mediante https o localhost).",
            "pt": "O navegador não permite gravar aqui (só através de https ou localhost)."
        },
        "Es läuft keine Aufnahme.": {
            "en": "No recording is in progress.",
            "fr": "Aucun enregistrement en cours.",
            "nl": "Er loopt geen opname.",
            "es": "No hay ninguna grabación en curso.",
            "pt": "Não há nenhuma gravação em curso."
        },
        "Neues Tupfer-Projekt „{0}“ in Nextcloud anlegen?": {
            "en": "Create new Tupfer project “{0}” in Nextcloud?",
            "fr": "Créer le nouveau projet Tupfer « {0} » dans Nextcloud ?",
            "nl": "Nieuw Tupfer-project „{0}” in Nextcloud aanmaken?",
            "es": "¿Crear el nuevo proyecto de Tupfer «{0}» en Nextcloud?",
            "pt": "Criar o novo projeto Tupfer «{0}» no Nextcloud?"
        },
        "nicht (mehr) angemeldet – bitte Büro neu laden und erneut anmelden": {
            "en": "not signed in (anymore) – please reload Büro and sign in again",
            "fr": "non connecté (ou session expirée) – recharger Büro et se reconnecter",
            "nl": "niet (meer) aangemeld – laad Büro opnieuw en meld je weer aan",
            "es": "sesión no iniciada (o caducada): vuelve a cargar Büro e inicia sesión de nuevo",
            "pt": "sessão não iniciada (ou expirada): recarregue o Büro e inicie sessão novamente"
        },
        "Dokument {0}": {
            "en": "Document {0}",
            "fr": "Document {0}",
            "nl": "Document {0}",
            "es": "Documento {0}",
            "pt": "Documento {0}"
        },
        "Tupfer Designer herunterladen": {
            "en": "Download Tupfer Designer",
            "fr": "Télécharger Tupfer Designer",
            "nl": "Tupfer Designer downloaden",
            "es": "Descargar Tupfer Designer",
            "pt": "Transferir o Tupfer Designer"
        },
        "Neueste Version für Windows, Linux und macOS": {
            "en": "Latest version for Windows, Linux and macOS",
            "fr": "Dernière version pour Windows, Linux et macOS",
            "nl": "Nieuwste versie voor Windows, Linux en macOS",
            "es": "Última versión para Windows, Linux y macOS",
            "pt": "Versão mais recente para Windows, Linux e macOS"
        },
        "Die Desktop-Version kann alles, was die Web-App kann, und läuft ohne Internet. Dazu kommen die Windows-Sprachausgabe und das Speichern auf den Stift unabhängig vom Browser. Ohne Installation geht es weiterhin im Browser: <a href=\"./\">Tupfer Designer im Browser öffnen</a>.": {
            "en": "The desktop version can do everything the web app can and works without internet. It also offers Windows text-to-speech and saving to the pen independently of the browser. You can still use it in the browser without installing anything: <a href=\"./\">Open Tupfer Designer in the browser</a>.",
            "fr": "La version de bureau fait tout ce que fait l'application web et fonctionne sans internet. S'y ajoutent la synthèse vocale de Windows et l'enregistrement sur le stylo, quel que soit le navigateur. Sans installation, tout reste possible dans le navigateur : <a href=\"./\">Ouvrir Tupfer Designer dans le navigateur</a>.",
            "nl": "De desktopversie kan alles wat de webapp kan en werkt zonder internet. Daarbij komen de Windows-tekst-naar-spraak en opslaan op de pen, onafhankelijk van de browser. Zonder installatie kan het nog steeds in de browser: <a href=\"./\">Tupfer Designer in de browser openen</a>.",
            "es": "La versión de escritorio hace todo lo que hace la aplicación web y funciona sin internet. Además ofrece la síntesis de voz de Windows y guardar en el lápiz con independencia del navegador. Sin instalar nada se puede seguir usando en el navegador: <a href=\"./\">Abrir Tupfer Designer en el navegador</a>.",
            "pt": "A versão de computador faz tudo o que a aplicação web faz e funciona sem internet. Oferece ainda a síntese de voz do Windows e permite guardar na caneta independentemente do navegador. Sem instalação, continua a funcionar no navegador: <a href=\"./\">Abrir o Tupfer Designer no navegador</a>."
        },
        "Für dieses Gerät": {
            "en": "For this device",
            "fr": "Pour cet appareil",
            "nl": "Voor dit apparaat",
            "es": "Para este dispositivo",
            "pt": "Para este dispositivo"
        },
        "Windows 10 und 11 (64 Bit)": {
            "en": "Windows 10 and 11 (64-bit)",
            "fr": "Windows 10 et 11 (64 bits)",
            "nl": "Windows 10 en 11 (64-bits)",
            "es": "Windows 10 y 11 (64 bits)",
            "pt": "Windows 10 e 11 (64 bits)"
        },
        "Setup herunterladen<small>.exe</small>": {
            "en": "Download setup<small>.exe</small>",
            "fr": "Télécharger l'installateur<small>.exe</small>",
            "nl": "Setup downloaden<small>.exe</small>",
            "es": "Descargar instalador<small>.exe</small>",
            "pt": "Transferir instalador<small>.exe</small>"
        },
        "Das Setup ist nicht signiert: Meldet Windows „Der Computer wurde geschützt“, auf „Weitere Informationen“ und dann „Trotzdem ausführen“ klicken.": {
            "en": "The setup is not signed: If Windows says “Windows protected your PC”, click “More info” and then “Run anyway”.",
            "fr": "L'installateur n'est pas signé : si Windows affiche « Windows a protégé votre ordinateur », cliquer sur « Informations complémentaires », puis « Exécuter quand même ».",
            "nl": "De setup is niet ondertekend: meldt Windows „Uw pc is beschermd door Windows”, klik dan op „Meer informatie” en daarna op „Toch uitvoeren”.",
            "es": "El instalador no está firmado: si Windows muestra «Windows protegió su PC», haz clic en «Más información» y luego en «Ejecutar de todas formas».",
            "pt": "O instalador não está assinado: se o Windows mostrar «O Windows protegeu o seu PC», clique em «Mais informações» e depois em «Executar mesmo assim»."
        },
        "64 Bit (x64)": {
            "en": "64-bit (x64)",
            "fr": "64 bits (x64)",
            "nl": "64-bits (x64)",
            "es": "64 bits (x64)",
            "pt": "64 bits (x64)"
        },
        "Paket herunterladen<small>.deb für Debian, Ubuntu, Mint …</small>": {
            "en": "Download package<small>.deb for Debian, Ubuntu, Mint …</small>",
            "fr": "Télécharger le paquet<small>.deb pour Debian, Ubuntu, Mint …</small>",
            "nl": "Pakket downloaden<small>.deb voor Debian, Ubuntu, Mint …</small>",
            "es": "Descargar paquete<small>.deb para Debian, Ubuntu, Mint …</small>",
            "pt": "Transferir pacote<small>.deb para Debian, Ubuntu, Mint …</small>"
        },
        "AppImage herunterladen<small>für alle Distributionen, ohne Installation</small>": {
            "en": "Download AppImage<small>for all distributions, no installation</small>",
            "fr": "Télécharger l'AppImage<small>pour toutes les distributions, sans installation</small>",
            "nl": "AppImage downloaden<small>voor alle distributies, zonder installatie</small>",
            "es": "Descargar AppImage<small>para todas las distribuciones, sin instalación</small>",
            "pt": "Transferir AppImage<small>para todas as distribuições, sem instalação</small>"
        },
        "Das AppImage in den Eigenschaften als „ausführbar“ markieren (oder <code>chmod +x Tupfer-Designer-Linux-x64.AppImage</code>) und starten.": {
            "en": "Mark the AppImage as “executable” in its properties (or <code>chmod +x Tupfer-Designer-Linux-x64.AppImage</code>) and start it.",
            "fr": "Marquer l'AppImage comme « exécutable » dans ses propriétés (ou <code>chmod +x Tupfer-Designer-Linux-x64.AppImage</code>) et la lancer.",
            "nl": "Markeer de AppImage in de eigenschappen als „uitvoerbaar” (of <code>chmod +x Tupfer-Designer-Linux-x64.AppImage</code>) en start hem.",
            "es": "Marca el AppImage como «ejecutable» en las propiedades (o <code>chmod +x Tupfer-Designer-Linux-x64.AppImage</code>) e inícialo.",
            "pt": "Marque o AppImage como «executável» nas propriedades (ou <code>chmod +x Tupfer-Designer-Linux-x64.AppImage</code>) e inicie-o."
        },
        "macOS 12 oder neuer": {
            "en": "macOS 12 or later",
            "fr": "macOS 12 ou plus récent",
            "nl": "macOS 12 of nieuwer",
            "es": "macOS 12 o posterior",
            "pt": "macOS 12 ou mais recente"
        },
        "Für Apple-Chip<small>M1, M2, M3 … (.dmg)</small>": {
            "en": "For Apple chip<small>M1, M2, M3 … (.dmg)</small>",
            "fr": "Pour puce Apple<small>M1, M2, M3 … (.dmg)</small>",
            "nl": "Voor Apple-chip<small>M1, M2, M3 … (.dmg)</small>",
            "es": "Para chip de Apple<small>M1, M2, M3 … (.dmg)</small>",
            "pt": "Para chip Apple<small>M1, M2, M3 … (.dmg)</small>"
        },
        "Für Intel-Prozessor<small>.dmg</small>": {
            "en": "For Intel processor<small>.dmg</small>",
            "fr": "Pour processeur Intel<small>.dmg</small>",
            "nl": "Voor Intel-processor<small>.dmg</small>",
            "es": "Para procesador Intel<small>.dmg</small>",
            "pt": "Para processador Intel<small>.dmg</small>"
        },
        "„Tupfer Designer“ in den Ordner „Programme“ ziehen. Die App ist nicht von Apple beglaubigt: beim ersten Start per Rechtsklick → „Öffnen“ bestätigen.": {
            "en": "Drag “Tupfer Designer” into the “Applications” folder. The app is not notarized by Apple: on first launch, right-click → “Open” to confirm.",
            "fr": "Glisser « Tupfer Designer » dans le dossier « Applications ». L'application n'est pas notariée par Apple : au premier lancement, confirmer par clic droit → « Ouvrir ».",
            "nl": "Sleep „Tupfer Designer” naar de map „Programma's”. De app is niet door Apple gecertificeerd: bevestig de eerste keer via rechtsklik → „Open”.",
            "es": "Arrastra «Tupfer Designer» a la carpeta «Aplicaciones». La aplicación no está certificada por Apple: la primera vez, confirma con clic derecho → «Abrir».",
            "pt": "Arraste «Tupfer Designer» para a pasta «Aplicações». A aplicação não está certificada pela Apple: no primeiro arranque, confirme com clique direito → «Abrir»."
        },
        "Ältere Versionen und Quelltext: <a href=\"https://github.com/ManniManfred/Tupfer/releases\">alle Versionen auf GitHub</a>. Der Tupfer Designer ist freie Software (MIT-Lizenz).": {
            "en": "Older versions and source code: <a href=\"https://github.com/ManniManfred/Tupfer/releases\">all versions on GitHub</a>. Tupfer Designer is free software (MIT license).",
            "fr": "Versions antérieures et code source : <a href=\"https://github.com/ManniManfred/Tupfer/releases\">toutes les versions sur GitHub</a>. Tupfer Designer est un logiciel libre (licence MIT).",
            "nl": "Oudere versies en broncode: <a href=\"https://github.com/ManniManfred/Tupfer/releases\">alle versies op GitHub</a>. Tupfer Designer is vrije software (MIT-licentie).",
            "es": "Versiones anteriores y código fuente: <a href=\"https://github.com/ManniManfred/Tupfer/releases\">todas las versiones en GitHub</a>. Tupfer Designer es software libre (licencia MIT).",
            "pt": "Versões anteriores e código-fonte: <a href=\"https://github.com/ManniManfred/Tupfer/releases\">todas as versões no GitHub</a>. O Tupfer Designer é software livre (licença MIT)."
        },
        "Version {0} vom {1}": {
            "en": "Version {0} of {1}",
            "fr": "Version {0} du {1}",
            "nl": "Versie {0} van {1}",
            "es": "Versión {0} del {1}",
            "pt": "Versão {0} de {1}"
        }
    };

    /** Sprache wie im Designer: seine Einstellung, sonst die des Browsers, sonst Deutsch. */
    const language = () => {
        const supported = ['de', 'en', 'fr', 'nl', 'es', 'pt'];
        let setting;
        try {
            setting = JSON.parse(localStorage.getItem('tupfer-einstellungen') || '{}').Language;
        } catch { }
        if (supported.includes(setting))
            return setting;
        const browser = (navigator.language || '').slice(0, 2).toLowerCase();
        return supported.includes(browser) ? browser : 'de';
    };

    /** Übersetzt einen Text und setzt die Werte für {0}, {1} … ein. */
    const translate = (german, ...values) =>
        (texts[german]?.[language()] ?? german).replace(/\{(\d+)\}/g, (all, i) => values[i] ?? all);

    /** Übersetzt alle Elemente mit data-t; Schlüssel ist ihr Inhalt samt Auszeichnung, Leerraum zusammengefasst. */
    const translatePage = () => {
        document.documentElement.lang = language();
        for (const element of document.querySelectorAll('[data-t]')) {
            const german = element.innerHTML.replace(/\s+/g, ' ').trim();
            const text = translate(german);
            if (text !== german)
                element.innerHTML = text;
        }
    };

    window.tupferText = translate;
    window.tupferLanguage = language;
    window.tupferTranslatePage = translatePage;
})();
