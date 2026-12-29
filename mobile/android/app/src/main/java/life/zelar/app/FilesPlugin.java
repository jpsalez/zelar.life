package life.zelar.app;

import android.content.Intent;
import android.net.Uri;
import android.util.Base64;
import androidx.activity.result.ActivityResult;
import com.getcapacitor.Plugin;
import com.getcapacitor.PluginCall;
import com.getcapacitor.PluginMethod;
import com.getcapacitor.annotation.ActivityCallback;
import com.getcapacitor.annotation.CapacitorPlugin;
import java.io.IOException;
import java.io.OutputStream;

/** Guarda um arquivo do site onde a pessoa escolher: dentro do app, o link de baixar não funciona. */
@CapacitorPlugin(name = "Files")
public class FilesPlugin extends Plugin {

    private byte[] content;

    @PluginMethod
    public void save(PluginCall call) {
        content = Base64.decode(call.getString("data"), Base64.DEFAULT);
        // O pedido vai para o estado da tela, que o Android limita a cerca de 1 MB.
        call.getData().remove("data");
        Intent choosePlace = new Intent(Intent.ACTION_CREATE_DOCUMENT)
            .addCategory(Intent.CATEGORY_OPENABLE)
            .setType(call.getString("type"))
            .putExtra(Intent.EXTRA_TITLE, call.getString("name"));
        startActivityForResult(call, choosePlace, "write");
    }

    @ActivityCallback
    private void write(PluginCall call, ActivityResult result) {
        Uri place = result.getData() == null ? null : result.getData().getData();
        // Sem o conteúdo: o Android fechou o app enquanto a pessoa escolhia.
        if (place != null && content == null) {
            call.reject("Não deu para guardar o arquivo. Tente de novo.");
            return;
        }
        if (place == null) {
            content = null;
            call.resolve();
            return;
        }
        try (OutputStream file = getContext().getContentResolver().openOutputStream(place)) {
            file.write(content);
        } catch (IOException | RuntimeException error) {
            call.reject("Não deu para guardar o arquivo.", error);
            return;
        }
        content = null;
        call.resolve();
    }
}
