import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { PeoplePage } from './people-page';
import { Person } from './people.models';

function person(id: number, name: string | null = null): Person {
  return { id, name, fileCount: 2, coverFaceId: id };
}

describe('PeoplePage', () => {
  let http: HttpTestingController;
  let fixture: ComponentFixture<PeoplePage>;
  let page: HTMLElement;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    http = TestBed.inject(HttpTestingController);
  });

  async function show(people: Person[]): Promise<void> {
    fixture = TestBed.createComponent(PeoplePage);
    TestBed.tick();
    http.expectOne('/api/people').flush(people);
    await fixture.whenStable();
    page = fixture.nativeElement;
  }

  function button(text: string): HTMLButtonElement {
    return [...page.querySelectorAll('button')].find((item) => item.textContent.includes(text))!;
  }

  function enterName(name: string): void {
    button('Add name').click();
    fixture.detectChanges();
    submitName(name);
  }

  function submitName(name: string): void {
    page.querySelector('input')!.value = name;
    page.querySelector('form')!.dispatchEvent(new Event('submit'));
    fixture.detectChanges();
  }

  async function refuse(): Promise<void> {
    http.expectOne('/api/people/2/name').flush({ id: 1 }, { status: 409, statusText: 'Conflict' });
    await vi.waitFor(() => expect(page.querySelector('[role=alertdialog]')).not.toBeNull());
  }

  it('gives a person a name', async () => {
    await show([person(1)]);

    enterName(' Anna ');

    const request = http.expectOne('/api/people/1/name').request;
    expect([request.method, request.body]).toEqual(['PUT', { name: 'Anna', joinExisting: false }]);
  });

  it('changes a name', async () => {
    await show([person(1, 'Anna')]);

    page.querySelector<HTMLButtonElement>('[aria-label="Change the name Anna"]')!.click();
    fixture.detectChanges();
    expect(page.querySelector('input')!.value).toBe('Anna');
    submitName('Sofie');

    expect(http.expectOne('/api/people/1/name').request.body).toEqual({
      name: 'Sofie',
      joinExisting: false,
    });
  });

  it.each(['the button', 'an empty field'])('removes a name with %s', async (way) => {
    await show([person(1, 'Anna')]);

    page.querySelector<HTMLButtonElement>('[aria-label="Change the name Anna"]')!.click();
    fixture.detectChanges();
    if (way === 'the button') {
      page.querySelector<HTMLButtonElement>('[aria-label="Remove the name"]')!.click();
    } else {
      submitName(' ');
    }

    const request = http.expectOne('/api/people/1/name');
    expect(request.request.method).toBe('DELETE');
    request.flush(null);
    await vi.waitFor(() => http.expectOne('/api/people').flush([person(1)]));
    await fixture.whenStable();
    expect(button('Add name')).toBeDefined();
  });

  it('asks before it puts two people together', async () => {
    await show([person(1, 'Élise'), person(2)]);

    enterName('Élise');
    await refuse();

    expect(page.querySelector('[role=alertdialog]')?.textContent).toContain('Élise already exists');
    button('Yes').click();
    expect(http.expectOne('/api/people/2/name').request.body).toEqual({
      name: 'Élise',
      joinExisting: true,
    });
  });

  it('moves the focus to No, and back to the name after it', async () => {
    await show([person(1, 'Anna'), person(2)]);
    document.body.append(page);

    enterName('Anna');
    await refuse();
    expect(document.activeElement).toBe(button('No'));
    button('No').click();
    await fixture.whenStable();

    expect(document.activeElement).toBe(page.querySelector('input'));
  });

  it('shows a long list in parts', async () => {
    await show(Array.from({ length: 100 }, (_, index) => person(index + 1)));
    expect(page.querySelectorAll('li')).toHaveLength(60);

    button('Show more (40)').click();
    fixture.detectChanges();

    expect(page.querySelectorAll('li')).toHaveLength(100);
    expect(button('Show more')).toBeUndefined();
  });
});
