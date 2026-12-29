package life.zelar.app;

import android.content.Intent;
import android.graphics.Color;
import android.os.Bundle;
import android.os.Environment;
import android.webkit.CookieManager;
import android.webkit.WebView;
import androidx.activity.EdgeToEdge;
import androidx.activity.OnBackPressedCallback;
import androidx.activity.SystemBarStyle;
import androidx.core.splashscreen.SplashScreen;
import com.getcapacitor.BridgeActivity;
import java.io.File;

/** A janela do Zelar: mostra o zelar.life e liga o site ao aparelho. */
public class MainActivity extends BridgeActivity {

    private static final String CLOSE_DIALOG =
        "[...document.querySelectorAll('dialog[open]')].slice(-1).map(dialog => dialog.close()).length > 0";

    @Override
    protected void onCreate(Bundle savedInstanceState) {
        SplashScreen.installSplashScreen(this);
        registerPlugin(FilesPlugin.class);
        deletePhotos();
        // Tela refeita pelo Android: o convite que a abriu já foi visto.
        if (savedInstanceState != null) {
            setIntent(new Intent());
        }
        super.onCreate(savedInstanceState);
        SystemBarStyle lightIcons = SystemBarStyle.dark(Color.TRANSPARENT);
        EdgeToEdge.enable(this, lightIcons, lightIcons);
        getOnBackPressedDispatcher().addCallback(this, new OnBackPressedCallback(true) {
            @Override
            public void handleOnBackPressed() {
                // Com um formulário ou aviso aberto, voltar fecha só ele.
                getBridge().getWebView().evaluateJavascript(CLOSE_DIALOG, closed -> {
                    if (!"true".equals(closed)) goBack();
                });
            }
        });
    }

    private void goBack() {
        WebView page = getBridge().getWebView();
        // Sem internet, a página anterior é a que falhou: voltar prenderia a pessoa aqui.
        if (page.canGoBack() && !page.getUrl().endsWith("/sem-internet.html")) {
            page.goBack();
        } else {
            moveTaskToBack(true);
        }
    }

    // O Capacitor chama também na abertura: vale para o app fechado e para o aberto.
    @Override
    protected void onNewIntent(Intent intent) {
        super.onNewIntent(intent);
        boolean fromRecents = (intent.getFlags() & Intent.FLAG_ACTIVITY_LAUNCHED_FROM_HISTORY) != 0;
        String link = intent.getDataString();
        if (!fromRecents && link != null && link.startsWith("https://zelar.life/convite/")) {
            getBridge().getWebView().loadUrl(link);
        }
    }

    // O Android demora a gravar os cookies: sem isto, fechar o app logo depois de entrar perde o login.
    @Override
    public void onPause() {
        super.onPause();
        CookieManager.getInstance().flush();
    }

    // As fotos de receita já foram enviadas ao site: não ficam no aparelho.
    private void deletePhotos() {
        File folder = getExternalFilesDir(Environment.DIRECTORY_PICTURES);
        File[] photos = folder == null ? null : folder.listFiles();
        if (photos == null) return;
        for (File photo : photos) {
            photo.delete();
        }
    }
}
