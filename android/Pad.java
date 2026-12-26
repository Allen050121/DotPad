package io.github.allen050121.dotpad;
import android.app.Activity;
import android.graphics.*;
import android.view.*;
import android.os.Bundle;
import android.net.*;
import java.io.*;
public final class Pad extends Activity {
 volatile boolean active,running=true;
 volatile LocalServerSocket server;
 private static final long EXIT_MS = 2000;
 private long lastBack = -1;
 private View grid;
 private void clearHint() {
  lastBack = -1;
  if (grid != null) grid.invalidate();
 }
 private void drawHint(Canvas canvas, Paint paint) {
  if (lastBack < 0) return;
  long remaining = EXIT_MS - (android.os.SystemClock.elapsedRealtime() - lastBack);
  if (remaining <= 0) { lastBack = -1; return; }
  float dp = getResources().getDisplayMetrics().density;
  long elapsed = EXIT_MS - remaining;
  float cx = grid.getWidth() / 2f;
  float t = Math.min(1f, elapsed / 400f);
  float offset = 50f * (float)Math.pow(1f - t, 3.6);
  float cy = (78f - offset) * dp;
  float opacity = Math.min(1f, Math.min(elapsed / 220f, remaining / 200f));
  int alpha = Math.round(255 * opacity);
  paint.setColor(Color.argb(alpha, 32, 32, 32));
  canvas.drawRoundRect(cx-72*dp, cy-28*dp, cx+72*dp, cy+28*dp, 17*dp, 17*dp, paint);
  String label = "再次滑动响应";
  paint.setTextSize(14 * dp);
  paint.setFakeBoldText(true);
  paint.setColor(Color.argb(alpha, 235, 235, 235));
  canvas.drawText(label, cx-paint.measureText(label)/2, cy-(paint.ascent()+paint.descent())/2, paint);
  paint.setFakeBoldText(false);
  if (elapsed < 400 || remaining <= 200) grid.postInvalidateOnAnimation();
  else grid.postInvalidateDelayed(remaining - 200);
 }
 private void handleBack() {
  long now = android.os.SystemClock.elapsedRealtime();
  if (lastBack >= 0 && now - lastBack < EXIT_MS) {
   lastBack = -1;
   active = false;
   finishAndRemoveTask();
   return;
  }
  lastBack = now;
  grid.invalidate();
  getWindow().getDecorView().performHapticFeedback(HapticFeedbackConstants.CLOCK_TICK);
  hideBars();
 }
 @Override public void onBackPressed() { handleBack(); }
 private static final class BackApi33 {
  static void register(Pad pad) {
   pad.getOnBackInvokedDispatcher().registerOnBackInvokedCallback(
    android.window.OnBackInvokedDispatcher.PRIORITY_DEFAULT,
    new android.window.OnBackInvokedCallback() {
     @Override public void onBackInvoked() { pad.handleBack(); }
    });
  }
 }
 void hideBars(){
  WindowInsetsController c=getWindow().getInsetsController();
  if(c!=null){c.setSystemBarsBehavior(WindowInsetsController.BEHAVIOR_SHOW_TRANSIENT_BARS_BY_SWIPE);c.hide(WindowInsets.Type.systemBars());}
 }
 public void onCreate(Bundle b){
  super.onCreate(b);Window w=getWindow();w.setDecorFitsSystemWindows(false);
  w.addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);
  grid = new View(this){
   final Paint p=new Paint(Paint.ANTI_ALIAS_FLAG);
   protected void onDraw(Canvas c){
    c.drawColor(Color.BLACK);p.setColor(Color.WHITE);
    int step=Math.max(24,Math.round(Math.max(getWidth(),getHeight())/28f));
    for(int x=(getWidth()%step+step)/2;x<getWidth();x+=step)
     for(int y=(getHeight()%step+step)/2%step;y<getHeight();y+=step)
      if(x>=step/4&&y>=step/4&&x<=getWidth()-step/4&&y<=getHeight()-step/4)c.drawCircle(x,y,step*.037f,p);
    drawHint(c,p);
   }
   private float startX, startY;
   private int edge;
   public boolean onTouchEvent(MotionEvent e){
    // Handle finger swipes only when Android delivers the whole gesture to this view.
    float dp=getResources().getDisplayMetrics().density;
    switch(e.getActionMasked()){
     case MotionEvent.ACTION_DOWN:
      startX=e.getX();startY=e.getY();edge=0;
      if(e.getToolType(0)==MotionEvent.TOOL_TYPE_FINGER)
       edge=startX<20*dp?1:startX>getWidth()-20*dp?-1:0;
      break;
     case MotionEvent.ACTION_UP:
      float dx=(e.getX()-startX)*edge;
      if(dx>64*dp && dx>1.6f*Math.abs(e.getY()-startY))handleBack();
      edge=0;break;
     case MotionEvent.ACTION_CANCEL:
     case MotionEvent.ACTION_POINTER_DOWN: edge=0;break;
    }
    return true;
   }
   public boolean onHoverEvent(MotionEvent e){return true;}
   public PointerIcon onResolvePointerIcon(MotionEvent e,int index){return PointerIcon.getSystemIcon(getContext(),PointerIcon.TYPE_NULL);}
  };
  setContentView(grid);
  hideBars();
  if (android.os.Build.VERSION.SDK_INT >= 33) BackApi33.register(this);
  new Thread(new Runnable(){public void run(){serve();}},"PadState").start();
 }
 void serve(){
  try{
   server=new LocalServerSocket("io.github.allen050121.dotpad.state");
   while(running){
    try(LocalSocket peer=server.accept()){
     int uid=peer.getPeerCredentials().getUid();
     if(uid!=2000&&uid!=0)continue;
     OutputStream out=peer.getOutputStream();
     while(running){
      // 0 = inactive. Preserve byte 1 for legacy reverse landscape.
      int rotation=getDisplay().getRotation();
      out.write(active ? (rotation==3 ? 1 : rotation+2) : 0);
      Thread.sleep(50);
     }
    }catch(IOException ex){if(!running)return;}
   }
  }catch(Exception ex){android.util.Log.e("DotPad","State channel",ex);}
 }
 public void onWindowFocusChanged(boolean f){super.onWindowFocusChanged(f);if(!f)clearHint();if(f)hideBars();active=f;}
 protected void onPause(){clearHint();active=false;super.onPause();}
 protected void onResume(){super.onResume();hideBars();active=hasWindowFocus();}
 public void onConfigurationChanged(android.content.res.Configuration c){super.onConfigurationChanged(c);clearHint();hideBars();}
 protected void onDestroy(){running=false;active=false;try{if(server!=null)server.close();}catch(IOException ignored){}super.onDestroy();}
}
