import { open } from "/browser/Demo.Client.mjs";

const app = await open();
app.start();
document.documentElement.dataset.ready = "true";
