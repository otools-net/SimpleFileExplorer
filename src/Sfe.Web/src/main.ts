import { bootstrapApplication } from '@angular/platform-browser';
import { App } from './app/app';
import { appConfig } from './app/app.config';
import { registerWorker, watchInstallPrompt } from './app/core/browser/installed-app';

// Before the app starts: the browser's offer to install comes once, early.
watchInstallPrompt();
bootstrapApplication(App, appConfig)
    .then(() => registerWorker())
    .catch((error) => console.error(error));
