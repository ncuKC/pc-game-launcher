namespace ConsoleLauncher;
public static class Reload{
 public static event Action? Needed;
 public static void Ask()=>Needed?.Invoke();
}
