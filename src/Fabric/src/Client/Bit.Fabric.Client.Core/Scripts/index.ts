
import './blazorStart';
import './bswup';
import './theme';
import './events';
import './reconnect';
import './textSize';
import { App } from './App';
import { WebInteropApp } from './WebInteropApp';
import { GoogleSignIn } from './GoogleSignIn';

// Expose classes on window global
(window as any).App = App;
(window as any).WebInteropApp = WebInteropApp;
(window as any).GoogleSignIn = GoogleSignIn;
