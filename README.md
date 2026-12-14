# Sitz & Steh

Eine kleine Windows-App, die dich beim Arbeiten stündlich mit einem Ton und einer Benachrichtigung ans Stehen oder Sitzen erinnert.

## Installieren

Lade das [ZIP des Repositories](https://github.com/vegedy/sitz-steh/archive/refs/heads/main.zip) herunter, entpacke es und starte `Installieren.cmd`. Die App läuft dann neben der Uhr und startet bei deiner nächsten Windows-Anmeldung wieder. Sie erscheint auch im Startmenü unter **Sitz & Steh**.

Die App braucht Windows mit .NET Framework 4.8 oder neuer. Die Installation gilt für dein Benutzerkonto und braucht keine Administratorrechte. Mit `Entfernen.cmd` kannst du die App samt Autostart deinstallieren.

## Bedienen

- **Ich sitze jetzt** und **Ich stehe jetzt** starten ab deinem Klick eine volle Stunde in der gewählten Haltung. Beide Aktionen gibt es auch im Menü des Symbols neben der Uhr.
- **Pause** hält die Restzeit an. Bei Bildschirmsperre und Standby pausiert die App automatisch.
- **Windows-Benachrichtigungen verwenden** schaltet von der App-Karte zur Windows-Meldung um. Standardmäßig ist das Häkchen aus.
- **Erinnerung testen** zeigt die gewählte Variante sofort. Über **Ton** und **Bei Windows-Anmeldung starten** kannst du Ton und Autostart einstellen.

Weitere Details stehen in der [Anleitung](ANLEITUNG.txt).

## Aus dem Quellcode bauen

Führe in PowerShell im Wurzelordner des Repositories aus:

```powershell
.\Quellcode\Bauen.ps1 -Tests
```

Das Skript verwendet den C#-Compiler aus .NET Framework und erzeugt `SitzSteh.exe`. Der Schalter `-Tests` führt die Timer- und Oberflächenprüfungen aus.
