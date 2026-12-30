import { open } from "/browser/Demo.Client.mjs";

const app = await open();
app.start(location.origin);
document.documentElement.dataset.ready = "true";
