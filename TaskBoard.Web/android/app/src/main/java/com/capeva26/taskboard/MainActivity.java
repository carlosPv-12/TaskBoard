package com.capeva26.taskboard;

import android.os.Bundle;
import com.getcapacitor.BridgeActivity;

public class MainActivity extends BridgeActivity {
    @Override
    public void onCreate(Bundle savedInstanceState) {
        // Los plugins propios se registran antes de super.onCreate
        registerPlugin(DictationPlugin.class);
        super.onCreate(savedInstanceState);
    }
}
