package android.os;

import java.util.HashMap;
import java.util.Map;

public final class Bundle {
    private final Map<String, String> held = new HashMap<>();

    public void putString(String name, String value) { held.put(name, value); }
    public String getString(String name) { return held.get(name); }
}
