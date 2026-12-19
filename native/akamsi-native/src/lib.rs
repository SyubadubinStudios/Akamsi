//! Akamsi native kernels.
//! Created by Ariana Mischa Fadhila of Syubadubin Studios.
//!
//! Every function here has a bit-for-bit equivalent managed fallback in `Akamsi.Native` (C#),
//! so the game runs even when this library is missing. Keep the algorithms in sync.

use std::collections::VecDeque;

const VERSION: u32 = 1;

#[no_mangle]
pub extern "C" fn akamsi_native_version() -> u32 {
    VERSION
}

#[inline(always)]
fn hash2(x: i32, y: i32, seed: u32) -> u32 {
    let mut h = (x as u32).wrapping_mul(0x27d4_eb2d) ^ (y as u32).wrapping_mul(0x1656_67b1) ^ seed.wrapping_mul(0x9e37_79b9);
    h ^= h >> 15;
    h = h.wrapping_mul(0x85eb_ca6b);
    h ^= h >> 13;
    h = h.wrapping_mul(0xc2b2_ae35);
    h ^= h >> 16;
    h
}

#[inline(always)]
fn lattice(x: i32, y: i32, seed: u32) -> f32 {
    (hash2(x, y, seed) & 0x00ff_ffff) as f32 / 16_777_215.0
}

#[inline(always)]
fn smooth(t: f32) -> f32 {
    t * t * (3.0 - 2.0 * t)
}

fn value_noise(x: f32, y: f32, seed: u32) -> f32 {
    let x0 = x.floor();
    let y0 = y.floor();
    let xi = x0 as i32;
    let yi = y0 as i32;
    let tx = smooth(x - x0);
    let ty = smooth(y - y0);
    let a = lattice(xi, yi, seed);
    let b = lattice(xi + 1, yi, seed);
    let c = lattice(xi, yi + 1, seed);
    let d = lattice(xi + 1, yi + 1, seed);
    let ab = a + (b - a) * tx;
    let cd = c + (d - c) * tx;
    ab + (cd - ab) * ty
}

/// Fills `out` (width*height floats, row-major) with fractal value noise in [0,1].
/// Returns 0 on success, -1 on invalid arguments.
#[no_mangle]
pub unsafe extern "C" fn akamsi_fbm_heightmap(
    out: *mut f32,
    width: i32,
    height: i32,
    seed: u32,
    frequency: f32,
    octaves: i32,
) -> i32 {
    if out.is_null() || width <= 0 || height <= 0 || octaves <= 0 || octaves > 12 {
        return -1;
    }
    let buf = std::slice::from_raw_parts_mut(out, (width * height) as usize);
    let mut norm = 0.0f32;
    let mut amp = 1.0f32;
    for _ in 0..octaves {
        norm += amp;
        amp *= 0.5;
    }
    for y in 0..height {
        for x in 0..width {
            let mut f = frequency;
            let mut a = 1.0f32;
            let mut sum = 0.0f32;
            for o in 0..octaves {
                sum += value_noise(x as f32 * f, y as f32 * f, seed.wrapping_add(o as u32 * 101)) * a;
                f *= 2.0;
                a *= 0.5;
            }
            buf[(y * width + x) as usize] = sum / norm;
        }
    }
    0
}

/// Breadth-first integration field for crowds: `blocked[i] != 0` marks walls.
/// `out_dist[i]` receives the step distance to (target_x, target_y), or 65535 if unreachable.
/// Hundreds of agents can then follow the steepest descent without running A* each.
#[no_mangle]
pub unsafe extern "C" fn akamsi_flow_field(
    blocked: *const u8,
    width: i32,
    height: i32,
    target_x: i32,
    target_y: i32,
    out_dist: *mut u16,
) -> i32 {
    if blocked.is_null() || out_dist.is_null() || width <= 0 || height <= 0 {
        return -1;
    }
    let n = (width * height) as usize;
    let walls = std::slice::from_raw_parts(blocked, n);
    let dist = std::slice::from_raw_parts_mut(out_dist, n);
    dist.fill(u16::MAX);
    if target_x < 0 || target_y < 0 || target_x >= width || target_y >= height {
        return -1;
    }
    let start = (target_y * width + target_x) as usize;
    if walls[start] != 0 {
        return 0;
    }
    let mut queue = VecDeque::with_capacity(n / 4 + 16);
    dist[start] = 0;
    queue.push_back(start);
    while let Some(i) = queue.pop_front() {
        let x = (i as i32) % width;
        let y = (i as i32) / width;
        let nd = dist[i].saturating_add(1);
        let neighbours = [(x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)];
        for (nx, ny) in neighbours {
            if nx < 0 || ny < 0 || nx >= width || ny >= height {
                continue;
            }
            let j = (ny * width + nx) as usize;
            if walls[j] != 0 || dist[j] != u16::MAX {
                continue;
            }
            dist[j] = nd;
            queue.push_back(j);
        }
    }
    0
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn heightmap_in_range() {
        let mut buf = vec![0f32; 32 * 32];
        let r = unsafe { akamsi_fbm_heightmap(buf.as_mut_ptr(), 32, 32, 7, 0.05, 4) };
        assert_eq!(r, 0);
        assert!(buf.iter().all(|v| (0.0..=1.0).contains(v)));
    }

    #[test]
    fn flow_field_distances() {
        let walls = vec![0u8; 5 * 5];
        let mut d = vec![0u16; 25];
        unsafe { akamsi_flow_field(walls.as_ptr(), 5, 5, 0, 0, d.as_mut_ptr()) };
        assert_eq!(d[24], 8);
    }
}
