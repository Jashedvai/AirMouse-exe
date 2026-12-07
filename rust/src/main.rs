// AirMouseReceiver (Rust) - Copyright (c) 2026 Jashed
use enigo::{Button, Coordinate, Direction, Enigo, Key, Keyboard, Mouse, Settings};
use futures_util::StreamExt;
use serde::Deserialize;
use tokio::net::TcpListener;
use tokio_tungstenite::accept_async;

#[derive(Debug, Deserialize)]
#[serde(tag = "type")]
enum Packet {
    #[serde(rename = "move")]
    Move { dx: f64, dy: f64 },
    #[serde(rename = "gyro")]
    Gyro { dx: f64, dy: f64 },
    #[serde(rename = "click")]
    Click { button: String },
    #[serde(rename = "scroll")]
    Scroll { dy: f64 },
    #[serde(rename = "key")]
    Key { key: String },
    #[serde(rename = "media")]
    Media { action: String },
}

#[tokio::main]
async fn main() {
    let addr = format!("0.0.0.0:{}", 8765);
    let listener = TcpListener::bind(&addr).await.expect("Failed to bind port");
    println!("AirMouse Receiver (Copyright Jashed) listening on {}", addr);

    while let Ok((stream, peer)) = listener.accept().await {
        println!("Connected: {}", peer);
        tokio::spawn(async move {
            let Ok(mut ws) = accept_async(stream).await else { return };
            let Ok(mut enigo) = Enigo::new(&Settings::default()) else { return };

            while let Some(Ok(msg)) = ws.next().await {
                if let Ok(text) = msg.to_text() {
                    if let Ok(packet) = serde_json::from_str::<Packet>(text) {
                        match packet {
                            Packet::Move { dx, dy } | Packet::Gyro { dx, dy } => {
                                let _ = enigo.move_mouse(dx.round() as i32, dy.round() as i32, Coordinate::Rel);
                            }
                            Packet::Click { button } => {
                                let btn = match button.as_str() {
                                    "right" => Button::Right,
                                    "middle" => Button::Middle,
                                    _ => Button::Left,
                                };
                                let _ = enigo.button(btn, Direction::Click);
                            }
                            Packet::Scroll { dy } => {
                                let _ = enigo.scroll(dy.round() as i32, enigo::Axis::Vertical);
                            }
                            Packet::Key { key } => {
                                if key == "Enter" {
                                    let _ = enigo.key(Key::Return, Direction::Click);
                                } else if key == "Backspace" {
                                    let _ = enigo.key(Key::Backspace, Direction::Click);
                                } else {
                                    let _ = enigo.text(&key);
                                }
                            }
                            Packet::Media { action } => {
                                match action.as_str() {
                                    "play_pause" => { let _ = enigo.key(Key::MediaPlayPause, Direction::Click); }
                                    "next" => { let _ = enigo.key(Key::MediaNextTrack, Direction::Click); }
                                    "prev" => { let _ = enigo.key(Key::MediaPrevTrack, Direction::Click); }
                                    "vol_up" => { let _ = enigo.key(Key::VolumeUp, Direction::Click); }
                                    "vol_down" => { let _ = enigo.key(Key::VolumeDown, Direction::Click); }
                                    "mute" => { let _ = enigo.key(Key::VolumeMute, Direction::Click); }
                                    _ => {}
                                }
                            }
                        }
                    }
                }
            }
        });
    }
}
