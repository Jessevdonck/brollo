import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { PersonPage } from './person-page';

describe('PersonPage', () => {
  let http: HttpTestingController;
  let fixture: ComponentFixture<PersonPage>;
  let page: HTMLElement;

  async function show(total: number): Promise<void> {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(PersonPage);
    fixture.componentRef.setInput('id', '3');
    page = fixture.nativeElement;
    TestBed.tick();
    http.expectOne('/api/people').flush([{ id: 3, name: 'Anna', fileCount: 2, coverFaceId: 12 }]);
    await sendFaces(200, total);
  }

  async function sendFaces(limit: number, total: number): Promise<void> {
    const count = Math.min(limit, total);
    const faces = Array.from({ length: count }, (_, id) => ({ id, path: `${id}.jpg` }));
    http.expectOne(`/api/people/3/faces?limit=${limit}`).flush({ total, faces });
    await fixture.whenStable();
  }

  function moveTo(name: string): void {
    page.querySelector<HTMLInputElement>('#new-name')!.value = name;
    page.querySelector('form')!.dispatchEvent(new Event('submit'));
  }

  it('moves the selected faces to someone else', async () => {
    await show(2);
    expect(page.querySelector('form')).toBeNull();

    page.querySelectorAll<HTMLButtonElement>('li button')[1].click();
    fixture.detectChanges();
    moveTo('Bram');

    const request = http.expectOne('/api/faces/move').request;
    expect(request.body).toEqual({ faceIds: [1], name: 'Bram' });
  });

  it('loads more faces and keeps the ones that are there', async () => {
    await show(250);
    expect(page.textContent).toContain('250 faces');

    page.querySelector<HTMLButtonElement>('.more')!.click();
    TestBed.tick();
    fixture.detectChanges();
    expect(page.querySelectorAll('li')).toHaveLength(200);
    await sendFaces(400, 250);

    expect(page.querySelectorAll('li')).toHaveLength(250);
    expect(page.querySelector('.more')).toBeNull();
  });

  it('stays on the page when there are more faces than the moved ones', async () => {
    await show(201);
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate');
    page.querySelectorAll<HTMLButtonElement>('li button').forEach((face) => face.click());
    fixture.detectChanges();

    moveTo('');
    http.expectOne('/api/faces/move').flush({ id: 4 });
    await vi.waitFor(() => http.expectOne('/api/people/3/faces?limit=200'));

    expect(navigate).not.toHaveBeenCalled();
  });
});
