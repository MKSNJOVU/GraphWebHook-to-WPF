# 🪟 Microsoft Graph Event-Driven Architecture

An end-to-end, serverless event-driven system that connects a Microsoft 365 Exchange Inbox to a desktop WPF application in real-time. 

When an email containing a `.json` attachment arrives in the monitored inbox, Microsoft Graph instantly fires a webhook to an Azure Function. The cloud function securely downloads the attachment, parses the data, and broadcasts it down a real-time SignalR WebSocket to a Caliburn.Micro WPF desktop client, triggering a custom UI event (and a dancing Shrek!).



## 🏗️ Architecture Stack
* **Cloud Provider:** Microsoft Azure
* **Backend:** .NET 8 Isolated Worker Azure Function
* **Real-Time Messaging:** Azure SignalR Service
* **Microsoft API:** Microsoft Graph API v5 (Webhooks & Mail)
* **Desktop Client:** WPF (Windows Presentation Foundation)
* **Architecture Pattern:** MVVM (Model-View-ViewModel) using Caliburn.Micro

---

## 🚀 How to Run This Project Locally

To run this on your own machine, you will need to provide your own Azure and Microsoft Graph credentials using the provided template files.

### Prerequisites
1. **.NET 8 SDK** installed on your machine.
2. **Visual Studio 2022** (Recommended).
3. An **Azure SignalR Service** resource (configured in *Serverless* mode).
4. A **Microsoft Entra ID (Azure AD)** App Registration with Graph API `Mail.Read` permissions.

### Step 1: Clone the Repository
Clone this monorepo to your local machine:

```bash
git clone [https://github.com/MKSNJOVU/GraphWebHook-to-WPF.git](https://github.com/MKSNJOVU/GraphWebHook-to-WPF.git)
```

### Step 2: Configure the Azure Function (Backend)
Navigate to the Azure Function project folder.

Locate the file named `local.settings.sample.json`.

Rename this file to `local.settings.json` (This file is git-ignored to protect your secrets).

Open the file and replace the placeholder values with your actual cloud keys:

```json
AzureSignalRConnectionString: Your Azure SignalR connection string.

GraphTenantId: Your Microsoft Entra Directory (Tenant) ID.

GraphClientId: Your Microsoft Entra Application (Client) ID.

GraphClientSecret: Your Microsoft Entra Client Secret.
```

### Step 3: Configure the WPF App (Frontend)
Navigate to the WPF project folder.

Locate the file named `.env.sample.`

Rename this file to `.env` (Also git-ignored).

Open the file and replace the placeholder URL with your local Azure Function URL _(e.g., http://localhost:7071/api)_.

Important: Ensure the .env file properties in Visual Studio are set to _**"Copy to Output Directory: Copy if newer"**_.
***

### 🎮 Usage Instructions
Start the Backend: Open the solution in Visual Studio, right-click the Azure Function project, and select Debug > Start New Instance. Wait for the local endpoints to initialize.

Start the Frontend: Right-click the WPF project and select Debug > Start New Instance. The UI should launch and display: "Waiting for webhooks..."

Activate the Subscription: In a web browser or Postman, ping your local CreateSubscription endpoint to tell Microsoft Graph to start watching the inbox.

Trigger the Event: Send an email to the monitored inbox with a .json file attached.

Watch the Magic: Within seconds, the WPF app will catch the WebSocket signal, download the JSON, populate the UI, and ... 😏
***

### ⚠️ Known Quirks
**Kestrel Async Enforcement:** This project uses purely asynchronous HttpResponseData and WriteAsync operations to bypass Kestrel's strict synchronous I/O bans in .NET 8.

**SignalR Output Binding:** The backend explicitly returns a SignalRMessageAction[] to prevent premature object disposal by the ASP.NET Core pipeline.

## License & Copyright
© 2026 Matthew Segujja. All Rights Reserved.

This source code and architecture are proprietary. No license is granted to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of this software without explicit prior written permission from the author.



