package com.capeva26.taskboard;

import android.app.Activity;
import android.content.ActivityNotFoundException;
import android.content.Intent;
import android.speech.RecognizerIntent;
import androidx.activity.result.ActivityResult;
import com.getcapacitor.JSObject;
import com.getcapacitor.Plugin;
import com.getcapacitor.PluginCall;
import com.getcapacitor.PluginMethod;
import com.getcapacitor.annotation.ActivityCallback;
import com.getcapacitor.annotation.CapacitorPlugin;
import java.util.ArrayList;

/**
 * Dictado con el reconocimiento de voz del sistema (el cuadro «Habla ahora» de Android).
 * No pide permiso de micrófono a la app: lo gestiona el propio servicio de voz del sistema.
 */
@CapacitorPlugin(name = "Dictation")
public class DictationPlugin extends Plugin {

    @PluginMethod
    public void start(PluginCall call) {
        Intent intent = new Intent(RecognizerIntent.ACTION_RECOGNIZE_SPEECH);
        intent.putExtra(RecognizerIntent.EXTRA_LANGUAGE_MODEL, RecognizerIntent.LANGUAGE_MODEL_FREE_FORM);
        intent.putExtra(RecognizerIntent.EXTRA_LANGUAGE, call.getString("language", "es-ES"));
        intent.putExtra(RecognizerIntent.EXTRA_PROMPT, call.getString("prompt", "Habla ahora"));
        intent.putExtra(RecognizerIntent.EXTRA_MAX_RESULTS, 1);

        try {
            startActivityForResult(call, intent, "dictationResult");
        } catch (ActivityNotFoundException e) {
            call.reject("unavailable");
        }
    }

    @ActivityCallback
    private void dictationResult(PluginCall call, ActivityResult result) {
        if (call == null) return;

        if (result.getResultCode() != Activity.RESULT_OK || result.getData() == null) {
            // Cerró el cuadro sin hablar
            call.reject("cancelled");
            return;
        }

        ArrayList<String> matches = result.getData().getStringArrayListExtra(RecognizerIntent.EXTRA_RESULTS);
        JSObject out = new JSObject();
        out.put("text", matches == null || matches.isEmpty() ? "" : matches.get(0));
        call.resolve(out);
    }
}
