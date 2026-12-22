import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Person } from '../people/people.models';
import { PeopleFilter } from './people-filter';

function person(id: number, name: string | null = null): Person {
  return { id, name, fileCount: 2, coverFaceId: id };
}

describe('PeopleFilter', () => {
  let fixture: ComponentFixture<PeopleFilter>;
  let element: HTMLElement;

  async function open(people: Person[]): Promise<void> {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    fixture = TestBed.createComponent(PeopleFilter);
    element = fixture.nativeElement;
    TestBed.tick();
    TestBed.inject(HttpTestingController).expectOne('/api/people').flush(people);
    await fixture.whenStable();
    element.querySelector('button')!.click();
    await fixture.whenStable();
  }

  async function type(text: string): Promise<void> {
    const field = element.querySelector('input')!;
    field.value = text;
    field.dispatchEvent(new Event('input'));
    await fixture.whenStable();
  }

  const faces = () => [...element.querySelectorAll('li button')];

  it('shows a part of a long list and finds the rest by name', async () => {
    const unnamed = Array.from({ length: 98 }, (_, index) => person(index + 10));
    await open([person(1, 'Anna'), person(2, 'Zoë Peeters'), ...unnamed]);
    expect(faces()).toHaveLength(24);
    expect(element.textContent).toContain('24 of 100');

    await type(' zoe');
    expect(faces().map((face) => face.textContent.trim())).toEqual(['Zoë Peeters']);

    await type('Bram');
    expect(faces()).toHaveLength(0);
    expect(element.textContent).toContain('Nobody with this name');
  });

  it('has no search field for a few people', async () => {
    await open([person(1, 'Anna'), person(2)]);

    expect(faces()).toHaveLength(2);
    expect(element.querySelector('input')).toBeNull();
  });
});
