// The public status page (Client.Core's StatusPublicPage) asks for its follow script at this address. In the app it is
// src/Client/Bit.Fabric.Client.Web/wwwroot/status-follow.js, which subscribes the browser to push for real; in the
// Workbench, Scripts/statusFollow.ts stands in for it and the page's Following switch picks how following ends, so this
// file does nothing on purpose.
export function restore() {
}
