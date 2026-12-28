package android.content;

import android.net.Uri;
import java.util.HashMap;
import java.util.Map;

public class Intent {
    public static final String ACTION_CREATE_DOCUMENT = "create";
    public static final String CATEGORY_OPENABLE = "openable";
    public static final String EXTRA_TITLE = "title";
    private final Map<String, String> extras = new HashMap<>();
    private Uri data;

    public Intent(String action) {}
    public Intent(Context from, Class<?> window) {}
    public Intent(Uri data) { this.data = data; }
    public Intent addCategory(String category) { return this; }
    public Intent setType(String type) { return this; }
    public Intent putExtra(String name, String value) { extras.put(name, value); return this; }
    public String getStringExtra(String name) { return extras.get(name); }
    public Uri getData() { return data; }
}
