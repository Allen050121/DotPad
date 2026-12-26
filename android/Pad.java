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
 private long lastBack = -1;
 private void handleBack() {
  long now = android.os.SystemClock.elapsedRealtime();
  if (lastBack >= 0 && now - lastBack <= 2000) {
   lastBack = -1;
   active = false;
   finishAndRemoveTask();
   return;
  }
  lastBack = now;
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
  setContentView(new View(this){
   final Paint p=new Paint(Paint.ANTI_ALIAS_FLAG);
   protected void onDraw(Canvas c){
    c.drawColor(Color.BLACK);p.setColor(Color.WHITE);
    int step=Math.max(24,Math.round(getWidth()/28f));
    for(int x=(getWidth()%step+step)/2;x<getWidth();x+=step)
     for(int y=(getHeight()%step+step)/2%step;y<getHeight();y+=step)
      if(x>=step/4&&y>=step/4&&x<=getWidth()-step/4&&y<=getHeight()-step/4)c.drawCircle(x,y,step*.037f,p);
   }
   public boolean onTouchEvent(MotionEvent e){return true;}
   public boolean onHoverEvent(MotionEvent e){return true;}
   public PointerIcon onResolvePointerIcon(MotionEvent e,int index){return PointerIcon.getSystemIcon(getContext(),PointerIcon.TYPE_NULL);}
  });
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
     while(running){out.write(active?1:0);Thread.sleep(100);}
    }catch(IOException ex){if(!running)return;}
   }
  }catch(Exception ex){android.util.Log.e("DotPad","State channel",ex);}
 }
 public void onWindowFocusChanged(boolean f){super.onWindowFocusChanged(f);if(!f)lastBack=-1;if(f)hideBars();active=f&&getDisplay().getRotation()==Surface.ROTATION_270;}
 protected void onPause(){lastBack=-1;active=false;super.onPause();}
 protected void onResume(){super.onResume();hideBars();active=hasWindowFocus()&&getDisplay().getRotation()==Surface.ROTATION_270;}
 protected void onDestroy(){running=false;active=false;try{if(server!=null)server.close();}catch(IOException ignored){}super.onDestroy();}
}



