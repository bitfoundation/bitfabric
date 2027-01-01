//+:cnd:noEmit

import './blazorStart';
import './bswup';
import './theme';
import './events';
import './reconnect';
import './textSize';
import { App } from './App';
import { WebInteropApp } from './WebInteropApp';
import { GoogleSignIn } from './GoogleSignIn';
//#if (theme == "Material")
import '../DesignSystems/Material/material';
//#endif
//#if (theme == "Glass")
import '../DesignSystems/Glass/glass';
//#endif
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
