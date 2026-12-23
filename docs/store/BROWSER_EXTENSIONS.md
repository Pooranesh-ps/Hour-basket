# Browser extension: draft for the stores

Texts for the Chrome Web Store, Microsoft Edge Add-ons and Firefox Add-ons. Nothing has been submitted. `python scripts/build-extensions.py` makes the files to upload. Brave installs from the Chrome Web Store.

The store for each browser gives the extension an ID. Add it to `extensions/native-host/chromium.json` and `BrowserSocketServer`, or the app will refuse the extension. Check whether the store accepts the `key` line in the Chromium manifest. If it does not, take it out of the uploaded file only.

## Texts

**Name:** HourBasket

**Summary** (Chrome allows 132 characters):

> Shows the HourBasket app on your PC which website is open, so you can see where your browser time goes.

**Description:**

> This extension belongs to HourBasket, a free screen time app for Windows. The app counts how long you use each program. With this extension it can also show which websites your browser time went to.
>
> It asks first. Nothing about websites leaves the browser until you press "Allow website tracking", and you can turn it off again at any time.
>
> Only the domain of the open tab, such as "example.com", goes to the HourBasket app on the same computer. Never the full address, the page title, the contents, or anything from private windows. Nothing goes to the internet.
>
> Without the HourBasket app this extension does nothing.

**Category:** Productivity, or the closest one.

## Privacy form

**Single purpose:**

> Tells the HourBasket app on the same computer the domain of the active tab, so that the app can show how long each website was used.

| Permission | Why |
| --- | --- |
| `tabs` | To read the address of the active tab when it changes. Only the domain is taken from it |
| `nativeMessaging` | To send that domain to the HourBasket app on this computer |
| `storage` | To remember whether the person allowed website tracking |
| `alarms` | To connect again after the app was closed |
| `http://127.0.0.1/*` | To reach the HourBasket app from the Microsoft Store, which browsers can't start through native messaging. This address is always the same computer |

- **Remote code:** no. All code is in the package.
- **Data that is used:** web history, because a domain with a time is a part of it. This is the careful answer, even though nothing leaves the computer.
- **Sold or passed on to others, used for something else, or used for credit decisions:** no, three times.
- **Privacy policy:** the same public address as for the app.

Firefox shows the same from the manifest, which declares `browsingActivity`.

## Notes for the reviewers

> The extension needs the HourBasket app for Windows. Without it, the popup says that the app was not found. To see it work, install the app, press "Allow website tracking" on the page that opens, and visit a website for a minute. The website then appears under "Websites" in the app.

## Pictures

| Picture | File |
| --- | --- |
| Screenshot, 1280 x 800 | [extension-1280x800.png](extension-1280x800.png) |
| Small tile, 440 x 280 | [chrome-tile-440x280.png](chrome-tile-440x280.png) |

`SCREENSHOTS=<folder> npm test` in `tests/extension` takes the screenshot again, and `scripts/make-icons.py` draws the tile.
