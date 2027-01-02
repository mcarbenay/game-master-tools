import {
  DirectionalLight, Group, HemisphereLight, Mesh, MeshStandardMaterial, PCFShadowMap, PerspectiveCamera, PlaneGeometry, PMREMGenerator,
  Quaternion, Scene, ShadowMaterial, Vector3, WebGLRenderer, type Texture,
} from 'three';
import { RoomEnvironment } from 'three/addons/environments/RoomEnvironment.js';
import type { ThrownDie } from '../characters/types';
import { lookOf, type DiceKit, type DieLook } from './kits';
import { geometryOf, loadFont, textureOf } from './model';
import { floorFor, FRAMES_PER_SECOND, ready, rollDice, type Throw } from './throwing';

/** In seconds. */
const PAUSE = 0.35;
const LINING_UP = 0.6;
const FLASH = 0.5;

/** A television does not need more, and its processor is often a small one. */
const MAX_PIXELS = 1920 * 1080;
const TILT = 0.3;
const SPILL = 0.4;
const UP = new Vector3(0, 1, 0);

interface Lane {
  element: HTMLElement;
  scene: Scene;
  camera: PerspectiveCamera;
  thrown: Throw;
  dice: { mesh: Mesh<ReturnType<typeof geometryOf>, MeshStandardMaterial>; die: ThrownDie }[];
  kit: DiceKit;
  /** On the clock of the page, in seconds. */
  began: number;
  settled: () => void;
  done: boolean;
}

/** Draws every throw on one canvas, each in the place of its element on the page. */
export class DiceStage {
  private readonly renderer: WebGLRenderer;
  private readonly light: Texture;
  private readonly lanes = new Map<string, Lane>();
  private readonly textures = new Map<string, Texture>();
  private readonly resized = new ResizeObserver(() => this.wake());
  private frame = 0;

  private constructor(
    private readonly canvas: HTMLCanvasElement,
    private readonly lost: () => void,
  ) {
    this.renderer = new WebGLRenderer({ canvas, alpha: true, antialias: true });
    this.renderer.autoClear = false;
    this.renderer.shadowMap.enabled = true;
    this.renderer.shadowMap.type = PCFShadowMap;
    const generator = new PMREMGenerator(this.renderer);
    this.light = generator.fromScene(new RoomEnvironment(), 0.04).texture;
    generator.dispose();
    this.resized.observe(canvas);
    canvas.addEventListener('webglcontextlost', lost);
  }

  /**
   * Fails where the screen cannot draw in three dimensions.
   * @param lost Called when it no longer can, and nothing will move again.
   */
  static async open(canvas: HTMLCanvasElement, lost: () => void) {
    await Promise.all([ready(), loadFont()]);
    return new DiceStage(canvas, lost);
  }

  /**
   * @param how still: shows the result at once. tight: in a place where no dice will roll.
   * @param settled Called when the dice can be read.
   */
  throwDice(id: string, element: HTMLElement, dice: ThrownDie[], kit: DiceKit, { still, tight }: { still: boolean; tight?: boolean }, settled: () => void) {
    this.remove(id);
    const { width, height } = element.getBoundingClientRect();
    const thrown = rollDice(dice, floorFor(dice.length, width / Math.max(1, height), tight), id);
    const scene = new Scene();
    scene.environment = this.light;
    scene.environmentIntensity = 0.45;
    const group = new Group();
    scene.add(group, ...lightsFor(thrown), groundFor(thrown));
    const lane: Lane = {
      element, scene, camera: new PerspectiveCamera(26), thrown, kit, settled, done: false,
      began: performance.now() / 1000 - (still ? 1000 : 0),
      dice: dice.map((die) => {
        const mesh = new Mesh(geometryOf(die.sides), new MeshStandardMaterial());
        mesh.castShadow = mesh.receiveShadow = true;
        this.dress(mesh.material, die.sides, lookOf(kit, 'neutral', die.risk));
        group.add(mesh);
        return { mesh, die };
      }),
    };
    this.lanes.set(id, lane);
    this.resized.observe(element);
    this.wake();
  }

  remove(id: string) {
    const lane = this.lanes.get(id);
    if (!lane) return;
    lane.scene.traverse((one) => {
      if (one instanceof DirectionalLight) one.dispose();
      if (one instanceof Mesh) one.material.dispose();
    });
    this.resized.unobserve(lane.element);
    this.lanes.delete(id);
    this.wake();
  }

  close() {
    this.canvas.removeEventListener('webglcontextlost', this.lost);
    cancelAnimationFrame(this.frame);
    this.resized.disconnect();
    [...this.lanes.keys()].forEach((id) => this.remove(id));
    cancelAnimationFrame(this.frame);
    this.textures.forEach((texture) => texture.dispose());
    this.light.dispose();
    this.renderer.dispose();
    this.renderer.forceContextLoss();
  }

  /** Draws until everything lies still, then leaves the processor alone. */
  private wake() {
    cancelAnimationFrame(this.frame);
    this.frame = requestAnimationFrame(() => this.draw());
  }

  private draw() {
    const { clientWidth, clientHeight } = this.canvas;
    const pixels = Math.min(window.devicePixelRatio, Math.sqrt(MAX_PIXELS / Math.max(1, clientWidth * clientHeight)));
    if (this.renderer.getPixelRatio() !== pixels) this.renderer.setPixelRatio(pixels);
    this.renderer.setSize(clientWidth, clientHeight, false);
    this.renderer.setViewport(0, 0, clientWidth, clientHeight);
    this.renderer.clear();

    const now = performance.now() / 1000;
    const origin = this.canvas.getBoundingClientRect();
    let moving = false;
    for (const lane of this.lanes.values()) {
      moving = this.move(lane, now - lane.began) || moving;
      const { left, bottom, width, height } = lane.element.getBoundingClientRect();
      if (width < 1 || height < 1) continue;
      aim(lane.camera, lane.thrown, width, height);
      // Wider than the lane: a die against the edge and its shadow are drawn whole.
      const [x, y] = [width * SPILL, height * SPILL];
      lane.camera.setViewOffset(width, height, -x, -y, width + 2 * x, height + 2 * y);
      this.renderer.setViewport(left - origin.left - x, origin.bottom - bottom - y, width + 2 * x, height + 2 * y);
      this.renderer.clearDepth();
      this.renderer.render(lane.scene, lane.camera);
    }
    if (moving) this.wake();
  }

  /** @returns Whether something will still change. */
  private move(lane: Lane, time: number) {
    const { thrown, dice, kit } = lane;
    const end = thrown.length / FRAMES_PER_SECOND;
    const lining = ease((time - end - PAUSE) / LINING_UP);
    const flash = (time - end - PAUSE - LINING_UP) / FLASH;
    const at = Math.min(time * FRAMES_PER_SECOND, thrown.length - 1);
    dice.forEach(({ mesh, die }, rank) => {
      const { start, frames, place, turn } = thrown.paths[rank];
      mesh.visible = at >= start;
      if (!mesh.visible) return;
      const before = Math.floor(at - start) * 7;
      const after = Math.min(before + 7, frames.length - 7);
      const part = at - Math.floor(at);
      mesh.position.fromArray(frames, before).lerp(new Vector3().fromArray(frames, after), part);
      mesh.quaternion.fromArray(frames, before + 3).slerp(new Quaternion().fromArray(frames, after + 3), part);
      if (lining > 0) {
        mesh.position.lerp(place, lining);
        mesh.position.y += Math.sin(lining * Math.PI) * 1.2;
        mesh.quaternion.slerp(turn, lining);
      }
      if (die.tone === 'neutral' || flash <= 0) return;
      const look = lookOf(kit, die.tone, die.risk);
      this.dress(mesh.material, die.sides, look);
      mesh.material.emissive.set(look.body);
      mesh.material.emissiveIntensity = Math.max(0, 1 - flash) * 1.6;
    });
    if (flash > 0 && !lane.done) {
      lane.done = true;
      lane.settled();
    }
    return flash < 1;
  }

  private dress(material: MeshStandardMaterial, sides: number, look: DieLook) {
    const key = JSON.stringify([sides, look]);
    let texture = this.textures.get(key);
    if (!texture) this.textures.set(key, (texture = textureOf(sides, look)));
    if (material.map === texture) return;
    material.map = texture;
    material.metalness = look.metal;
    material.roughness = look.rough;
    material.needsUpdate = true;
  }
}

function lightsFor({ floor }: Throw) {
  const reach = Math.hypot(floor.width, floor.depth) / 2 + 2;
  const sun = new DirectionalLight('#fff2dc', 2);
  sun.position.set(-0.45, 1, -0.35).multiplyScalar(reach * 2.5);
  sun.castShadow = true;
  sun.shadow.mapSize.set(1024, 1024);
  sun.shadow.radius = 3;
  sun.shadow.normalBias = 0.03;
  Object.assign(sun.shadow.camera, { left: -reach, right: reach, top: reach, bottom: -reach, near: 0.1, far: reach * 6 });
  return [sun, new HemisphereLight('#dcd8ff', '#1a1630', 0.5)];
}

/** Only the shadows show: what lies under stays visible. */
function groundFor({ floor }: Throw) {
  const ground = new Mesh(new PlaneGeometry(floor.width * 3, floor.depth * 4), new ShadowMaterial({ opacity: 0.5 }));
  ground.rotation.x = -Math.PI / 2;
  ground.receiveShadow = true;
  return ground;
}

/** From above, leaning a little, far enough to see the whole floor. */
function aim(camera: PerspectiveCamera, { floor }: Throw, width: number, height: number) {
  const ratio = width / height;
  const half = Math.tan((camera.fov * Math.PI) / 360);
  const distance = Math.max(floor.depth / 2 / half, floor.width / 2 / (half * ratio)) + 2;
  camera.aspect = ratio;
  camera.position.set(0, Math.cos(TILT) * distance, Math.sin(TILT) * distance);
  camera.up.copy(UP);
  camera.lookAt(0, 0.4, 0);
  camera.updateProjectionMatrix();
}

const ease = (part: number) => {
  const inside = Math.min(1, Math.max(0, part));
  return inside * inside * (3 - 2 * inside);
};
