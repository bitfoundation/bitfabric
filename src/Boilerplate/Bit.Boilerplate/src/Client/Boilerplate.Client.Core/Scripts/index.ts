//+:cnd:noEmit

import './bswup';
import './theme';
import './events';
import './reconnect';
import { App } from './App';
import { WebInteropApp } from './WebInteropApp';
import { GoogleSignIn } from './GoogleSignIn';
//#if (ads == true)
import { Ads } from './Ads';
//#endif

// Expose classes on window global
//#if (ads == true)
(window as any).Ads = Ads;
//#endif
(window as any).App = App;
(window as any).WebInteropApp = WebInteropApp;
(window as any).GoogleSignIn = GoogleSignIn;
