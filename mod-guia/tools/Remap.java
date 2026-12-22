import java.io.*; import java.nio.file.*; import java.util.*; import java.util.zip.GZIPInputStream;
import net.fabricmc.loader.impl.lib.tinyremapper.*;

/** Troca os nomes das classes entre intermediary (jogo) e named (yarn, legivel). uso: Remap <mapa.gz> <paraNamed|paraJogo> <classpath;...> <entrada=saida>... */
public class Remap {
    public static void main(String[] a) throws Exception {
        boolean toNamed = a[1].equals("paraNamed");
        List<String[]> rows = new ArrayList<>(); Map<String, String> cls = new HashMap<>();
        try (BufferedReader r = new BufferedReader(new InputStreamReader(new GZIPInputStream(new FileInputStream(a[0])), "UTF-8"))) {
            String l; r.readLine(); String owner = null;
            while ((l = r.readLine()) != null) {
                String[] p = l.split("\t", -1);
                if (p[0].equals("c")) { owner = p[1]; cls.put(p[1], p[2].isEmpty() ? p[1] : p[2]); }
                else if (p.length > 4 && p[0].isEmpty() && (p[1].equals("m") || p[1].equals("f"))) rows.add(new String[]{p[1], owner, p[2], p[3], p[4]});
            }
        }
        IMappingProvider prov = out -> {
            cls.forEach((i, n) -> { if (toNamed) out.acceptClass(i, n); else out.acceptClass(n, i); });
            for (String[] m : rows) {
                String o = toNamed ? m[1] : cls.get(m[1]), d = toNamed ? m[2] : desc(m[2], cls), s = toNamed ? m[3] : m[4], t = toNamed ? m[4] : m[3];
                if (s.startsWith("<")) continue;
                IMappingProvider.Member k = new IMappingProvider.Member(o, s, d);
                if (m[0].equals("m")) out.acceptMethod(k, t); else out.acceptField(k, t);
            }
        };
        TinyRemapper tr = TinyRemapper.newRemapper((lv, m) -> { if (lv.toString().equals("ERROR")) System.err.println(m); }).withMappings(prov).build();
        for (String c : a[2].split(";")) if (!c.isEmpty()) tr.readClassPathAsync(Paths.get(c));
        Map<InputTag, Path> outs = new LinkedHashMap<>();
        for (int i = 3; i < a.length; i++) { String[] io = a[i].split("="); InputTag t = tr.createInputTag(); outs.put(t, Paths.get(io[1])); tr.readInputsAsync(t, Paths.get(io[0])); }
        for (Map.Entry<InputTag, Path> e : outs.entrySet()) {
            Files.deleteIfExists(e.getValue());
            try (OutputConsumerPath o = new OutputConsumerPath.Builder(e.getValue()).build()) { tr.apply(o, e.getKey()); }
        }
        tr.finish();
    }
    static String desc(String d, Map<String, String> c) {
        StringBuilder b = new StringBuilder(); int i = 0;
        while (i < d.length()) { char h = d.charAt(i++); b.append(h); if (h == 'L') { int e = d.indexOf(';', i); String n = d.substring(i, e); b.append(c.getOrDefault(n, n)).append(';'); i = e + 1; } }
        return b.toString();
    }
}
