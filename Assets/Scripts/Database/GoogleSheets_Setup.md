# Google Sheets Setup for `DatabaseManager`

This connects Unity to a **100% free Google Spreadsheet** using Google Apps Script. Each tab keeps **strictly one row per team (`TeamID`)**, adding new columns dynamically whenever needed.

## Step 1: Create the Google Sheet
1. Go to [Google Sheets](https://sheets.google.com) and create a new spreadsheet (e.g., `Trapped_PlayerLogs`).
2. Open **Extensions → Apps Script**.

## Step 2: Paste the Apps Script (`Code.gs`)
Replace any default code in `Code.gs` with the following:

```javascript
function doPost(e) {
  var lock = LockService.getScriptLock();
  lock.waitLock(10000);

  try {
    var data = JSON.parse(e.postData.contents);
    var ss = SpreadsheetApp.getActiveSpreadsheet();
    var sheetName = (data.sheetName || "Logs").toString().trim();
    var sheet = ss.getSheetByName(sheetName);
    if (!sheet) {
      sheet = ss.insertSheet(sheetName);
    }

    var keyColumn = (data.keyColumn || "TeamID").toString().trim();
    var rowKey = (data.rowKey || "").toString().trim();
    if (rowKey === "") {
      return jsonResponse({ ok: false, error: "Missing TeamID (rowKey)." });
    }

    var entries = data.entries || [];

    var headers = ensureHeaders(sheet, keyColumn, entries);
    var keyColIndex = findHeaderIndex(headers, keyColumn);
    var targetRow = findOrCreateTeamRow(sheet, keyColIndex, rowKey);

    // Always keep TeamID in the key column for this row.
    sheet.getRange(targetRow, keyColIndex).setValue(rowKey);

    for (var i = 0; i < entries.length; i++) {
      var entry = entries[i];
      if (!entry || !entry.columnName) continue;

      var colIndex = findHeaderIndex(headers, entry.columnName.trim());
      if (colIndex <= 0) continue;

      var newValue = entry.value != null ? entry.value.toString() : "";
      sheet.getRange(targetRow, colIndex).setValue(newValue);
    }

    return jsonResponse({ ok: true, row: targetRow });
  } catch (err) {
    return jsonResponse({ ok: false, error: err.toString() });
  } finally {
    lock.releaseLock();
  }
}

function ensureHeaders(sheet, keyColumn, entries) {
  var lastCol = sheet.getLastColumn();
  var headers = lastCol > 0
    ? sheet.getRange(1, 1, 1, lastCol).getValues()[0].map(function (h) { return h.toString().trim(); })
    : [];

  if (findHeaderIndex(headers, keyColumn) <= 0) {
    headers.push(keyColumn);
    sheet.getRange(1, headers.length).setValue(keyColumn);
  }

  for (var i = 0; i < entries.length; i++) {
    var colName = entries[i] && entries[i].columnName ? entries[i].columnName.trim() : "";
    if (colName !== "" && findHeaderIndex(headers, colName) <= 0) {
      headers.push(colName);
      sheet.getRange(1, headers.length).setValue(colName);
    }
  }

  return headers;
}

function findHeaderIndex(headers, name) {
  var target = name.toLowerCase();
  for (var i = 0; i < headers.length; i++) {
    if (headers[i].toLowerCase() === target) {
      return i + 1; // 1-based sheet column
    }
  }
  return -1;
}

function findOrCreateTeamRow(sheet, keyColIndex, rowKey) {
  var lastRow = sheet.getLastRow();
  var normalizedKey = rowKey.toLowerCase();

  if (keyColIndex > 0 && lastRow >= 2) {
    var keyValues = sheet.getRange(2, keyColIndex, lastRow - 1, 1).getValues();
    for (var i = 0; i < keyValues.length; i++) {
      if (keyValues[i][0].toString().trim().toLowerCase() === normalizedKey) {
        return i + 2; // Reuse the existing row for this TeamID
      }
    }
  }

  return Math.max(lastRow + 1, 2);
}

function jsonResponse(obj) {
  return ContentService
    .createTextOutput(JSON.stringify(obj))
    .setMimeType(ContentService.MimeType.JSON);
}
```

## Step 3: Deploy as Web App
1. Click **Deploy → New deployment** (or **Deploy → Manage deployments → Edit → New version** if updating an existing deployment).
2. Select type: **Web app**.
3. Set:
   - **Execute as:** `Me`
   - **Who has access:** `Anyone` *(required so Unity builds can POST without OAuth login)*.
4. Click **Deploy**, authorize permissions if prompted, and copy the **Web app URL** (`https://script.google.com/macros/s/.../exec`).

## Step 4: Configure in Unity
1. Create an empty GameObject in your starting scene named `DatabaseManager` and attach `DatabaseManager.cs`.
2. Paste your Web App URL into **Web App Url** in the Inspector.

## Step 5: Example Usage in Code

```csharp
// 1. In the Main Menu: register the team (creates or updates the single row for this TeamID)
DatabaseManager.Instance.StartSession(
    teamId: teamIdInput.text,
    teamName: teamNameInput.text
);

// 2. Anywhere in gameplay (triggers, timers, etc.) — updates that same team's row:
DatabaseManager.Instance.LogEntry("Door1_Opened", true);                    // Creates column if missing; logs "Logged [2026-12-18 17:32:42]"
DatabaseManager.Instance.LogEntry("Door1_Opened", false);                   // Logs "Logged"
DatabaseManager.Instance.LogEntry("Score", GameManager.Instance.Score.ToString(), true);
```
